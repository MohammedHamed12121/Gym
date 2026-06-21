namespace GymManager.Business.Services;

using System.Globalization;
using GymManager.Business.Models;
using GymManager.Core.Enums;
using GymManager.Core.Models;
using Microsoft.Data.Sqlite;

public sealed class SubscriptionService
{
	private readonly string connectionString;

	public SubscriptionService(string databasePath)
	{
		DatabasePath = databasePath;

		var databaseDirectory = Path.GetDirectoryName(databasePath);
		if (!string.IsNullOrWhiteSpace(databaseDirectory))
		{
			Directory.CreateDirectory(databaseDirectory);
		}

		connectionString = new SqliteConnectionStringBuilder
		{
			DataSource = databasePath
		}.ToString();

		InitializeDatabase();
	}

	public string DatabasePath { get; }

	public int CreateSubscription(AddSubscriptionRequest request)
	{
		var planService = new PlanService(DatabasePath);
		var plan = planService.GetPlanById(request.PlanId)
			?? throw new InvalidOperationException($"Plan with Id {request.PlanId} not found.");

		var durationDays = GetPeriodDurationDays(plan.Period);
		var activatedAt = request.ActivatedAt.Date;
		var finishedDate = activatedAt.AddDays(durationDays);
		var price = plan.Price;

		var trainerName = string.Empty;
		if (request.TrainerId.HasValue)
		{
			var trainerService = new TrainerService(DatabasePath);
			var trainer = trainerService.GetTrainerById(request.TrainerId.Value);
			trainerName = trainer?.Name ?? string.Empty;
		}

		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			INSERT INTO Subscriptions (MemberId, PlanId, TrainerId, Price, CreatedAt, ActivatedAt, FinishedDate, Status)
			VALUES ($memberId, $planId, $trainerId, $price, $createdAt, $activatedAt, $finishedDate, $status);
			SELECT last_insert_rowid();
			""";

		command.Parameters.AddWithValue("$memberId", request.MemberId);
		command.Parameters.AddWithValue("$planId", request.PlanId);
		command.Parameters.AddWithValue("$trainerId", (object?)request.TrainerId ?? DBNull.Value);
		command.Parameters.AddWithValue("$price", price);
		command.Parameters.AddWithValue("$createdAt", ToDatabaseDate(DateTime.Now));
		command.Parameters.AddWithValue("$activatedAt", ToDatabaseDate(activatedAt));
		command.Parameters.AddWithValue("$finishedDate", ToDatabaseDate(finishedDate));
		command.Parameters.AddWithValue("$status", (int)SubscriptionStatus.Active);

		var subscriptionId = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);

		var financeService = new FinanceService(DatabasePath);
		financeService.AddTransaction(new AddFinanceTransactionRequest(
			Type: TransactionType.Income,
			Amount: price,
			Category: "اشتراك",
			ReferenceId: subscriptionId,
			ReferenceType: "Subscription",
			Description: $"اشتراك {plan.Name} للعضو {request.MemberId}",
			TransactionDate: activatedAt));

		if (request.TrainerId.HasValue)
		{
			var memberService = new MemberDirectoryService(DatabasePath);
			var memberName = memberService.GetMemberName(request.MemberId);
			var trainerService = new TrainerService(DatabasePath);
			trainerService.AssignMemberToTrainer(request.TrainerId.Value, memberName);
		}

		return subscriptionId;
	}

	public IReadOnlyList<SubscriptionListItem> SearchSubscriptions(
		string? searchText,
		int? planTypeId,
		int? trainerId,
		int? planId)
	{
		var search = searchText?.Trim() ?? string.Empty;

		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		var conditions = new List<string>();
		var parameters = new Dictionary<string, object?>();

		if (!string.IsNullOrWhiteSpace(search))
		{
			if (int.TryParse(search, NumberStyles.None, CultureInfo.InvariantCulture, out var memberId) && memberId > 0)
			{
				conditions.Add("(m.Id = $searchId OR m.FullName LIKE $searchName)");
				parameters["$searchId"] = memberId;
				parameters["$searchName"] = $"%{search}%";
			}
			else
			{
				conditions.Add("m.FullName LIKE $searchName");
				parameters["$searchName"] = $"%{search}%";
			}
		}

		if (planTypeId.HasValue && planTypeId.Value > 0)
		{
			conditions.Add("pt.Id = $planTypeId");
			parameters["$planTypeId"] = planTypeId.Value;
		}

		if (trainerId.HasValue && trainerId.Value > 0)
		{
			conditions.Add("s.TrainerId = $trainerId");
			parameters["$trainerId"] = trainerId.Value;
		}

		if (planId.HasValue && planId.Value > 0)
		{
			conditions.Add("s.PlanId = $planId");
			parameters["$planId"] = planId.Value;
		}

		var whereClause = conditions.Count > 0
			? "WHERE " + string.Join(" AND ", conditions)
			: string.Empty;

		command.CommandText = $"""
			SELECT s.Id, s.MemberId, m.FullName, p.Name, COALESCE(pt.Name, ''), COALESCE(t.Name, ''),
				   s.Price, s.ActivatedAt, s.FinishedDate
			FROM Subscriptions s
			INNER JOIN Members m ON m.Id = s.MemberId
			INNER JOIN Plans p ON p.Id = s.PlanId
			LEFT JOIN PlanTypes pt ON pt.Id = p.PlanTypeId
			LEFT JOIN Trainers t ON t.Id = s.TrainerId
			{whereClause}
			ORDER BY s.Id DESC
			LIMIT 50;
			""";

		foreach (var kvp in parameters)
		{
			command.Parameters.AddWithValue(kvp.Key, kvp.Value ?? DBNull.Value);
		}

		using var reader = command.ExecuteReader();
		var items = new List<SubscriptionListItem>();

		while (reader.Read())
		{
			var finishedDate = FromDatabaseDate(reader.GetString(8));
			var status = CalculateSubscriptionStatus(finishedDate);

			items.Add(new SubscriptionListItem
			{
				Id = reader.GetInt32(0),
				MemberId = reader.GetInt32(1),
				MemberName = reader.GetString(2),
				PlanName = reader.GetString(3),
				PlanTypeName = reader.GetString(4),
				TrainerName = reader.GetString(5),
				PriceText = $"{reader.GetDecimal(6):F2} ج.م",
				ActivatedAtText = FromDatabaseDate(reader.GetString(7)).ToString("yyyy-MM-dd"),
				FinishedDateText = finishedDate.ToString("yyyy-MM-dd"),
				Status = GetStatusName(status),
				StatusColorHex = GetStatusColorHex(status),
				CanReactivate = status == SubscriptionStatus.Finished,
				CanCheckIn = status != SubscriptionStatus.Finished
			});
		}

		return items;
	}

	public IReadOnlyList<SubscriptionListItem> GetMemberSubscriptions(int memberId)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT s.Id, s.MemberId, m.FullName, p.Name, COALESCE(pt.Name, ''), COALESCE(t.Name, ''),
				   s.Price, s.ActivatedAt, s.FinishedDate
			FROM Subscriptions s
			INNER JOIN Members m ON m.Id = s.MemberId
			INNER JOIN Plans p ON p.Id = s.PlanId
			LEFT JOIN PlanTypes pt ON pt.Id = p.PlanTypeId
			LEFT JOIN Trainers t ON t.Id = s.TrainerId
			WHERE s.MemberId = $memberId
			ORDER BY s.Id DESC;
			""";

		command.Parameters.AddWithValue("$memberId", memberId);

		using var reader = command.ExecuteReader();
		var items = new List<SubscriptionListItem>();

		while (reader.Read())
		{
			var finishedDate = FromDatabaseDate(reader.GetString(8));
			var status = CalculateSubscriptionStatus(finishedDate);

			items.Add(new SubscriptionListItem
			{
				Id = reader.GetInt32(0),
				MemberId = reader.GetInt32(1),
				MemberName = reader.GetString(2),
				PlanName = reader.GetString(3),
				PlanTypeName = reader.GetString(4),
				TrainerName = reader.GetString(5),
				PriceText = $"{reader.GetDecimal(6):F2} ج.م",
				ActivatedAtText = FromDatabaseDate(reader.GetString(7)).ToString("yyyy-MM-dd"),
				FinishedDateText = finishedDate.ToString("yyyy-MM-dd"),
				Status = GetStatusName(status),
				StatusColorHex = GetStatusColorHex(status),
				CanReactivate = status == SubscriptionStatus.Finished,
				CanCheckIn = status != SubscriptionStatus.Finished
			});
		}

		return items;
	}

	public Subscription? GetSubscriptionById(int subscriptionId)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT Id, MemberId, PlanId, TrainerId, Price, CreatedAt, ActivatedAt, FinishedDate, Status
			FROM Subscriptions
			WHERE Id = $id;
			""";

		command.Parameters.AddWithValue("$id", subscriptionId);

		using var reader = command.ExecuteReader();
		if (!reader.Read())
		{
			return null;
		}

		return new Subscription
		{
			Id = reader.GetInt32(0),
			MemberId = reader.GetInt32(1),
			PlanId = reader.GetInt32(2),
			TrainerId = reader.IsDBNull(3) ? null : reader.GetInt32(3),
			Price = reader.GetDecimal(4),
			CreatedAt = FromDatabaseDate(reader.GetString(5)),
			ActivatedAt = FromDatabaseDate(reader.GetString(6)),
			FinishedDate = FromDatabaseDate(reader.GetString(7)),
			Status = (SubscriptionStatus)reader.GetInt32(8)
		};
	}

	public int ReactivateSubscription(int subscriptionId, DateTime newActivatedAt)
	{
		var existing = GetSubscriptionById(subscriptionId)
			?? throw new InvalidOperationException($"Subscription with Id {subscriptionId} not found.");

		var planService = new PlanService(DatabasePath);
		var plan = planService.GetPlanById(existing.PlanId)
			?? throw new InvalidOperationException($"Plan with Id {existing.PlanId} not found.");

		var durationDays = GetPeriodDurationDays(plan.Period);
		var activatedAt = newActivatedAt.Date;
		var finishedDate = activatedAt.AddDays(durationDays);

		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			INSERT INTO Subscriptions (MemberId, PlanId, TrainerId, Price, CreatedAt, ActivatedAt, FinishedDate, Status)
			VALUES ($memberId, $planId, $trainerId, $price, $createdAt, $activatedAt, $finishedDate, $status);
			SELECT last_insert_rowid();
			""";

		command.Parameters.AddWithValue("$memberId", existing.MemberId);
		command.Parameters.AddWithValue("$planId", existing.PlanId);
		command.Parameters.AddWithValue("$trainerId", (object?)existing.TrainerId ?? DBNull.Value);
		command.Parameters.AddWithValue("$price", plan.Price);
		command.Parameters.AddWithValue("$createdAt", ToDatabaseDate(DateTime.Now));
		command.Parameters.AddWithValue("$activatedAt", ToDatabaseDate(activatedAt));
		command.Parameters.AddWithValue("$finishedDate", ToDatabaseDate(finishedDate));
		command.Parameters.AddWithValue("$status", (int)SubscriptionStatus.Active);

		var newSubscriptionId = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);

		var financeService = new FinanceService(DatabasePath);
		financeService.AddTransaction(new AddFinanceTransactionRequest(
			Type: TransactionType.Income,
			Amount: plan.Price,
			Category: "اشتراك",
			ReferenceId: newSubscriptionId,
			ReferenceType: "Subscription",
			Description: $"تجديد اشتراك {plan.Name} للعضو {existing.MemberId}",
			TransactionDate: activatedAt));

		return newSubscriptionId;
	}

	public IReadOnlyList<PlanListItem> GetAllPlans()
	{
		return new PlanService(DatabasePath).GetAllPlans();
	}

	public IReadOnlyList<PlanTypeListItem> GetAllPlanTypes()
	{
		return new PlanTypeService(DatabasePath).GetAllPlanTypes();
	}

	public IReadOnlyList<TrainerListItem> GetTrainersByPlanTypeId(int planTypeId)
	{
		return new TrainerService(DatabasePath).GetTrainersByPlanTypeId(planTypeId);
	}

	public IReadOnlyList<TrainerListItem> GetAllTrainers()
	{
		return new TrainerService(DatabasePath).GetAllTrainers();
	}

	private void InitializeDatabase()
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			CREATE TABLE IF NOT EXISTS Subscriptions (
				Id INTEGER PRIMARY KEY AUTOINCREMENT,
				MemberId INTEGER NOT NULL,
				PlanId INTEGER NOT NULL,
				TrainerId INTEGER NULL,
				Price REAL NOT NULL,
				CreatedAt TEXT NOT NULL,
				ActivatedAt TEXT NOT NULL,
				FinishedDate TEXT NOT NULL,
				Status INTEGER NOT NULL DEFAULT 1
			);
			""";

		command.ExecuteNonQuery();
	}

	private SqliteConnection OpenConnection()
	{
		var connection = new SqliteConnection(connectionString);
		connection.Open();
		return connection;
	}

	private static int GetPeriodDurationDays(Period period)
	{
		return period switch
		{
			Period.Daily => 1,
			Period.Quarter => 90,
			Period.Year => 365,
			_ => 30
		};
	}

	private static SubscriptionStatus CalculateSubscriptionStatus(DateTime finishedDate)
	{
		if (finishedDate < DateTime.Today)
		{
			return SubscriptionStatus.Finished;
		}

		return finishedDate <= DateTime.Today.AddDays(7)
			? SubscriptionStatus.AboutToFinish
			: SubscriptionStatus.Active;
	}

	private static string GetStatusName(SubscriptionStatus status)
	{
		return status switch
		{
			SubscriptionStatus.Finished => "منتهي",
			SubscriptionStatus.AboutToFinish => "تجديد قريب",
			_ => "نشط"
		};
	}

	private static string GetStatusColorHex(SubscriptionStatus status)
	{
		return status switch
		{
			SubscriptionStatus.Finished => "#C2410C",
			SubscriptionStatus.AboutToFinish => "#B7791F",
			_ => "#22A06B"
		};
	}

	private static string ToDatabaseDate(DateTime date)
	{
		return date.ToString("O", CultureInfo.InvariantCulture);
	}

	private static DateTime FromDatabaseDate(string date)
	{
		return DateTime.Parse(date, CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind);
	}
}
