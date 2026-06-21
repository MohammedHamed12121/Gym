namespace GymManager.Business.Services;

using System.Globalization;
using System.Text;
using GymManager.Business.Models;
using GymManager.Core.Enums;
using GymManager.Core.Models;
using Microsoft.Data.Sqlite;

public sealed class TrainerService
{
	private readonly string connectionString;

	public TrainerService(string databasePath)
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

	public int AddTrainer(AddTrainerRequest request)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		var paymentDay = request.PaymentDay > 0 && request.PaymentDay <= 31
			? request.PaymentDay
			: DateTime.DaysInMonth(DateTime.Now.Year, DateTime.Now.Month);

		var now = DateTime.Now;

		command.CommandText = """
			INSERT INTO Trainers (Name, YearsOfExperience, StartAt, Status, ActiveAt, SalaryType, SalaryPerMonth, SalaryPerMember, Experiences, Courses, PlanTypeId, PaymentDay, CreatedAt)
			VALUES ($name, $yearsOfExperience, $startAt, $status, $activeAt, $salaryType, $salaryPerMonth, $salaryPerMember, $experiences, $courses, $planTypeId, $paymentDay, $createdAt);
			SELECT last_insert_rowid();
			""";

		command.Parameters.AddWithValue("$name", request.Name.Trim());
		command.Parameters.AddWithValue("$yearsOfExperience", request.YearsOfExperience);
		command.Parameters.AddWithValue("$startAt", ToDatabaseDate(request.StartAt.Date));
		command.Parameters.AddWithValue("$status", (int)TrainerStatus.Active);
		command.Parameters.AddWithValue("$activeAt", ToDatabaseDate(now));
		command.Parameters.AddWithValue("$salaryType", (int)request.SalaryType);
		command.Parameters.AddWithValue("$salaryPerMonth", request.SalaryPerMonth);
		command.Parameters.AddWithValue("$salaryPerMember", request.SalaryPerMember);
		command.Parameters.AddWithValue("$experiences", request.Experiences ?? string.Empty);
		command.Parameters.AddWithValue("$courses", request.Courses ?? string.Empty);
		command.Parameters.AddWithValue("$planTypeId", request.PlanTypeId);
		command.Parameters.AddWithValue("$paymentDay", paymentDay);
		command.Parameters.AddWithValue("$createdAt", ToDatabaseDate(now));

		return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
	}

	public void ToggleStatus(int trainerId)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			UPDATE Trainers
			SET Status = CASE WHEN Status = $active THEN $notActive ELSE $active END,
				ActiveAt = CASE WHEN Status = $active THEN NULL ELSE $activeAt END
			WHERE Id = $id;
			""";

		command.Parameters.AddWithValue("$id", trainerId);
		command.Parameters.AddWithValue("$active", (int)TrainerStatus.Active);
		command.Parameters.AddWithValue("$notActive", (int)TrainerStatus.NotActive);
		command.Parameters.AddWithValue("$activeAt", ToDatabaseDate(DateTime.Now));
		command.ExecuteNonQuery();
	}

	public IReadOnlyList<TrainerListItem> GetAllTrainers()
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT t.Id, t.Name, t.YearsOfExperience, t.Status, t.SalaryType, t.SalaryPerMonth, t.SalaryPerMember, t.Members, t.Experiences, t.Courses, t.PlanTypeId,
				   COALESCE(pt.Name, '') AS PlanTypeName, t.PaymentDay
			FROM Trainers t
			LEFT JOIN PlanTypes pt ON pt.Id = t.PlanTypeId
			ORDER BY t.Id DESC;
			""";

		using var reader = command.ExecuteReader();
		var items = new List<TrainerListItem>();

		var financeService = new FinanceService(DatabasePath);
		var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
		var monthEnd = monthStart.AddMonths(1).AddDays(-1);
		var paidTrainerIds = financeService.GetPaidTrainerIds(monthStart, monthEnd);

		while (reader.Read())
		{
			var status = (TrainerStatus)reader.GetInt32(3);
			var salaryType = (SalaryType)reader.GetInt32(4);
			var salaryPerMonth = reader.GetDecimal(5);
			var salaryPerMember = reader.GetDecimal(6);
			var members = reader.IsDBNull(7) ? string.Empty : reader.GetString(7);
			var memberCount = string.IsNullOrWhiteSpace(members) ? 0 : members.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
			var salaryTotal = CalculateSalaryTotal(salaryType, salaryPerMonth, salaryPerMember, memberCount);
			var planTypeId = reader.GetInt32(10);

			var paymentDay = reader.IsDBNull(12) ? DateTime.DaysInMonth(DateTime.Now.Year, DateTime.Now.Month) : reader.GetInt32(12);

			var id = reader.GetInt32(0);
			var isPaidThisMonth = paidTrainerIds.Contains(id);
			items.Add(new TrainerListItem
			{
				Id = id,
				IdText = $"رقم المدرب: {id}",
				Name = reader.GetString(1),
				YearsOfExperienceText = $"{reader.GetInt32(2)} سنة",
				SalaryTypeText = GetSalaryTypeName(salaryType),
				SalaryTotalText = $"{salaryTotal:F2} ج.م",
				MemberCount = memberCount.ToString(),
				Status = GetStatusName(status),
				StatusColorHex = GetStatusColorHex(status),
				IsActive = status == TrainerStatus.Active,
				PlanTypeId = planTypeId,
				PlanTypeName = reader.GetString(11),
				PaymentDayText = $"يوم {paymentDay} من الشهر",
				IsPaidThisMonth = isPaidThisMonth,
				PaymentStatusText = isPaidThisMonth ? "تم الصرف" : "لم يصرف",
				PaymentStatusColor = isPaidThisMonth ? "#22A06B" : "#C2410C"
			});
		}

		return items;
	}

	public Trainer? GetTrainerById(int trainerId)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT Id, Name, YearsOfExperience, StartAt, Status, ActiveAt, SalaryType, SalaryPerMonth, SalaryPerMember, Members, Experiences, Courses, PlanTypeId, PaymentDay, CreatedAt
			FROM Trainers
			WHERE Id = $id;
			""";

		command.Parameters.AddWithValue("$id", trainerId);

		using var reader = command.ExecuteReader();
		if (!reader.Read())
		{
			return null;
		}

		return new Trainer
		{
			Id = reader.GetInt32(0),
			Name = reader.GetString(1),
			YearsOfExperience = reader.GetInt32(2),
			StartAt = FromDatabaseDate(reader.GetString(3)),
			Status = (TrainerStatus)reader.GetInt32(4),
			ActiveAt = reader.IsDBNull(5) ? null : FromDatabaseDate(reader.GetString(5)),
			SalaryType = (SalaryType)reader.GetInt32(6),
			SalaryPerMonth = reader.GetDecimal(7),
			SalaryPerMember = reader.GetDecimal(8),
			Members = reader.IsDBNull(9) ? string.Empty : reader.GetString(9),
			Experiences = reader.IsDBNull(10) ? string.Empty : reader.GetString(10),
			Courses = reader.IsDBNull(11) ? string.Empty : reader.GetString(11),
			PlanTypeId = reader.GetInt32(12),
			PaymentDay = reader.IsDBNull(13) ? DateTime.DaysInMonth(DateTime.Now.Year, DateTime.Now.Month) : reader.GetInt32(13),
			CreatedAt = FromDatabaseDate(reader.GetString(14))
		};
	}

	public TrainerDetails? GetTrainerDetails(int trainerId)
	{
		var trainer = GetTrainerById(trainerId);
		if (trainer is null)
		{
			return null;
		}

		var memberCount = string.IsNullOrWhiteSpace(trainer.Members) ? 0 : trainer.Members.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
		var salaryTotal = CalculateSalaryTotal(trainer.SalaryType, trainer.SalaryPerMonth, trainer.SalaryPerMember, memberCount);

		var planType = new PlanTypeService(DatabasePath).GetPlanTypeById(trainer.PlanTypeId);
		var planTypeName = planType?.Name ?? string.Empty;

		var financeService = new FinanceService(DatabasePath);
		var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
		var monthEnd = monthStart.AddMonths(1).AddDays(-1);
		var paidIds = financeService.GetPaidTrainerIds(monthStart, monthEnd);
		var isPaidThisMonth = paidIds.Contains(trainerId);

		var lastPaymentDate = GetLastPaymentDate(trainerId);

		return new TrainerDetails(
			Id: trainer.Id,
			IdText: $"رقم المدرب: {trainer.Id}",
			Name: trainer.Name,
			YearsOfExperienceText: $"{trainer.YearsOfExperience} سنة خبرة",
			StartAtText: trainer.StartAt.ToString("yyyy-MM-dd"),
			ActiveAtText: trainer.ActiveAt?.ToString("yyyy-MM-dd") ?? string.Empty,
			Status: GetStatusName(trainer.Status),
			StatusColorHex: GetStatusColorHex(trainer.Status),
			SalaryTypeText: GetSalaryTypeName(trainer.SalaryType),
			SalaryTotal: salaryTotal,
			SalaryTotalText: $"{salaryTotal:F2} ج.م",
			SalaryPerMonthText: trainer.SalaryPerMonth > 0 ? $"{trainer.SalaryPerMonth:F2} ج.م / شهرياً" : string.Empty,
			SalaryPerMemberText: trainer.SalaryPerMember > 0 ? $"{trainer.SalaryPerMember:F2} ج.م / لكل عضو" : string.Empty,
			Members: trainer.Members,
			MembersCountText: memberCount > 0 ? $"{memberCount} أعضاء" : "لا يوجد أعضاء",
			Experiences: FormatList(trainer.Experiences),
			Courses: FormatList(trainer.Courses),
			PlanTypeName: planTypeName,
			PaymentDayText: $"يوم {trainer.PaymentDay} من الشهر",
			IsPaidThisMonth: isPaidThisMonth,
			PaymentStatusText: isPaidThisMonth ? "تم الصرف" : "لم يصرف",
			PaymentStatusColor: isPaidThisMonth ? "#22A06B" : "#C2410C",
			CreatedAtText: trainer.CreatedAt.ToString("yyyy-MM-dd"),
			LastPaymentDateText: lastPaymentDate?.ToString("yyyy-MM-dd") ?? "لم يتم الصرف بعد",
			CanActivate: trainer.Status == TrainerStatus.NotActive,
			CanPaySalary: trainer.Status == TrainerStatus.Active && !isPaidThisMonth);
	}

	public void AssignMemberToTrainer(int trainerId, string memberName)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			UPDATE Trainers
			SET Members = CASE
				WHEN Members = '' THEN $memberName
				ELSE Members || ', ' || $memberName
			END
			WHERE Id = $id;
			""";

		command.Parameters.AddWithValue("$id", trainerId);
		command.Parameters.AddWithValue("$memberName", memberName);
		command.ExecuteNonQuery();
	}

	public decimal GetTrainerTotalSalary(int trainerId)
	{
		var trainer = GetTrainerById(trainerId);
		if (trainer is null) return 0;

		var memberCount = string.IsNullOrWhiteSpace(trainer.Members) ? 0 : trainer.Members.Split(',', StringSplitOptions.RemoveEmptyEntries).Length;
		return CalculateSalaryTotal(trainer.SalaryType, trainer.SalaryPerMonth, trainer.SalaryPerMember, memberCount);
	}

	public IReadOnlyList<TrainerListItem> GetTrainersByPlanTypeId(int planTypeId)
	{
		return GetAllTrainers().Where(t => t.PlanTypeId == planTypeId).ToList();
	}

	public bool IsValidAddTrainerRequest(AddTrainerRequest request, out string validationMessage)
	{
		if (string.IsNullOrWhiteSpace(request.Name))
		{
			validationMessage = "اسم المدرب مطلوب.";
			return false;
		}

		if (request.YearsOfExperience < 0)
		{
			validationMessage = "سنوات الخبرة يجب أن تكون قيمة موجبة.";
			return false;
		}

		if (request.SalaryType == SalaryType.Monthly || request.SalaryType == SalaryType.MonthlyPlusPerMember)
		{
			if (request.SalaryPerMonth < 0)
			{
				validationMessage = "الراتب الشهري يجب أن يكون قيمة موجبة.";
				return false;
			}
		}

		if (request.SalaryType == SalaryType.PerMember || request.SalaryType == SalaryType.MonthlyPlusPerMember)
		{
			if (request.SalaryPerMember < 0)
			{
				validationMessage = "راتب العضو يجب أن يكون قيمة موجبة.";
				return false;
			}
		}

		validationMessage = string.Empty;
		return true;
	}

	private static decimal CalculateSalaryTotal(SalaryType salaryType, decimal salaryPerMonth, decimal salaryPerMember, int memberCount)
	{
		return salaryType switch
		{
			SalaryType.Monthly => salaryPerMonth,
			SalaryType.PerMember => salaryPerMember * memberCount,
			SalaryType.MonthlyPlusPerMember => salaryPerMonth + (salaryPerMember * memberCount),
			_ => 0
		};
	}

	private static string FormatList(string input)
	{
		if (string.IsNullOrWhiteSpace(input))
		{
			return string.Empty;
		}

		var items = input.Split('\r', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		return string.Join("\n", items.Select(item => $"• {item}"));
	}

	private DateTime? GetLastPaymentDate(int trainerId)
	{
		using var connection = OpenConnection();
		connection.Open();
		using var command = connection.CreateCommand();
		command.CommandText = """
			SELECT TransactionDate
			FROM FinanceTransactions
			WHERE ReferenceType = 'Trainer' AND ReferenceId = $id AND Type = $outgoingType
			ORDER BY TransactionDate DESC
			LIMIT 1;
			""";
		command.Parameters.AddWithValue("$id", trainerId);
		command.Parameters.AddWithValue("$outgoingType", (int)TransactionType.Outgoing);

		var result = command.ExecuteScalar();
		if (result is string dateStr)
		{
			return FromDatabaseDate(dateStr);
		}
		return null;
	}

	private void InitializeDatabase()
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			CREATE TABLE IF NOT EXISTS Trainers (
				Id INTEGER PRIMARY KEY AUTOINCREMENT,
				Name TEXT NOT NULL,
				YearsOfExperience INTEGER NOT NULL DEFAULT 0,
				StartAt TEXT NOT NULL,
				Status INTEGER NOT NULL DEFAULT 1,
				ActiveAt TEXT NULL,
				SalaryType INTEGER NOT NULL DEFAULT 1,
				SalaryPerMonth REAL NOT NULL DEFAULT 0,
				SalaryPerMember REAL NOT NULL DEFAULT 0,
				Members TEXT NOT NULL DEFAULT '',
				Experiences TEXT NOT NULL DEFAULT '',
				Courses TEXT NOT NULL DEFAULT '',
				PlanTypeId INTEGER NOT NULL,
				PaymentDay INTEGER NOT NULL DEFAULT 31,
				CreatedAt TEXT NOT NULL
			);
			""";

		command.ExecuteNonQuery();

		try
		{
			using var alterCommand = connection.CreateCommand();
			alterCommand.CommandText = "ALTER TABLE Trainers ADD COLUMN PlanTypeId INTEGER NOT NULL DEFAULT 0;";
			alterCommand.ExecuteNonQuery();
		}
		catch (SqliteException)
		{
		}

		try
		{
			using var alterCommand = connection.CreateCommand();
			alterCommand.CommandText = "ALTER TABLE Trainers ADD COLUMN PaymentDay INTEGER NOT NULL DEFAULT 31;";
			alterCommand.ExecuteNonQuery();
		}
		catch (SqliteException)
		{
		}
	}

	private SqliteConnection OpenConnection()
	{
		var connection = new SqliteConnection(connectionString);
		connection.Open();
		return connection;
	}

	private static string GetStatusName(TrainerStatus status)
	{
		return status switch
		{
			TrainerStatus.NotActive => "غير نشط",
			_ => "نشط"
		};
	}

	private static string GetStatusColorHex(TrainerStatus status)
	{
		return status switch
		{
			TrainerStatus.NotActive => "#6B7280",
			_ => "#22A06B"
		};
	}

	private static string GetSalaryTypeName(SalaryType salaryType)
	{
		return salaryType switch
		{
			SalaryType.PerMember => "لكل عضو",
			SalaryType.MonthlyPlusPerMember => "شهري + لكل عضو",
			_ => "شهري"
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
