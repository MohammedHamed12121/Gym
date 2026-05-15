namespace GymManager.Business.Services;

using System.Globalization;
using GymManager.Business.Models;
using GymManager.Core.Enums;
using GymManager.Core.Models;
using Microsoft.Data.Sqlite;

public sealed class MemberDirectoryService
{
	private readonly string connectionString;
	private readonly PlanService planService;

	public MemberDirectoryService(string databasePath)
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

		planService = new PlanService(databasePath);

		InitializeDatabase();
		SeedMembersIfEmpty();
	}

	public string DatabasePath { get; }

	public int AddMember(AddMemberRequest request)
	{
		var plan = planService.GetPlanById(request.PlanId)
			?? throw new InvalidOperationException($"Plan with Id {request.PlanId} not found.");

		var durationDays = GetPeriodDurationDays(plan.Period);
		var startDate = request.StartDate.Date;
		var endDate = startDate.AddDays(durationDays);

		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			INSERT INTO Members (FullName, PhoneNumber, Plan, PlanId, PlanName, StartDate, EndDate, CreatedAt, IsCanceled, CanceledAt)
			VALUES ($fullName, $phoneNumber, $plan, $planId, $planName, $startDate, $endDate, $createdAt, 0, NULL);
			SELECT last_insert_rowid();
			""";

		command.Parameters.AddWithValue("$fullName", request.FullName.Trim());
		command.Parameters.AddWithValue("$phoneNumber", request.PhoneNumber.Trim());
		command.Parameters.AddWithValue("$plan", (int)MembershipPlan.Monthly);
		command.Parameters.AddWithValue("$planId", request.PlanId);
		command.Parameters.AddWithValue("$planName", request.PlanName);
		command.Parameters.AddWithValue("$startDate", ToDatabaseDate(startDate));
		command.Parameters.AddWithValue("$endDate", ToDatabaseDate(endDate));
		command.Parameters.AddWithValue("$createdAt", ToDatabaseDate(DateTime.Now));

		return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
	}

	public void CancelMembership(int memberId)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			UPDATE Members
			SET IsCanceled = 1,
				CanceledAt = $canceledAt
			WHERE Id = $id;
			""";

		command.Parameters.AddWithValue("$id", memberId);
		command.Parameters.AddWithValue("$canceledAt", ToDatabaseDate(DateTime.Now));
		command.ExecuteNonQuery();
	}

	public IReadOnlyList<MemberListItem> SearchMembers(string? searchText)
	{
		var search = searchText?.Trim() ?? string.Empty;
		var members = LoadMembers();

		if (ShouldSearchByExactMemberId(search, out var memberId))
		{
			return members
				.Where(member => member.Id == memberId)
				.Select(CreateListItem)
		.Take(30)
		.ToList();
        }

		return members
			.Where(member => MatchesText(member, search))
			.Select(CreateListItem)
		.Take(30)
		.ToList();
	}

	public DashboardSummary GetDashboardSummary()
	{
		var members = LoadMembers();

		return new DashboardSummary(
			ActiveMembers: members.Count(member => !member.IsCanceled && member.EndDate >= DateTime.Today),
			ExpiringMembers: members.Count(member => !member.IsCanceled && member.EndDate >= DateTime.Today && member.EndDate <= DateTime.Today.AddDays(7)),
			TodayCheckIns: 0,
			ExpiredSubscriptions: members.Count(member => !member.IsCanceled && member.EndDate < DateTime.Today));
	}

	public MemberDetails? GetMemberDetails(int memberId)
	{
		var member = LoadMembers().FirstOrDefault(member => member.Id == memberId);
		if (member is null)
		{
			return null;
		}

		var status = GetStatus(member);

		return new MemberDetails(
			MemberId: member.Id,
			MemberIdText: $"رقم العضوية: {member.Id}",
			Name: member.FullName,
			Phone: member.PhoneNumber,
			Plan: member.PlanName,
			StartDateText: $"تاريخ البداية: {member.StartDate:dd MMMM yyyy}",
			EndDateText: $"تاريخ الانتهاء: {member.EndDate:dd MMMM yyyy}",
			CreatedAtText: $"تاريخ التسجيل: {member.CreatedAt:dd MMMM yyyy}",
			CanceledAtText: member.CanceledAt is null ? string.Empty : $"تاريخ الإلغاء: {member.CanceledAt:dd MMMM yyyy}",
			Status: GetStatusName(status),
			StatusColorHex: GetStatusColorHex(status),
			RemainingDaysText: GetRemainingDaysText(member),
			CanCancelMembership: !member.IsCanceled);
	}

	public bool IsValidAddMemberRequest(AddMemberRequest request, out string validationMessage)
	{
		if (string.IsNullOrWhiteSpace(request.FullName))
		{
			validationMessage = "اسم العضو مطلوب.";
			return false;
		}

		if (string.IsNullOrWhiteSpace(request.PhoneNumber))
		{
			validationMessage = "رقم الهاتف مطلوب.";
			return false;
		}

		if (request.PlanId <= 0)
		{
			validationMessage = "الرجاء اختيار خطة.";
			return false;
		}

		validationMessage = string.Empty;
		return true;
	}

	private void InitializeDatabase()
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			CREATE TABLE IF NOT EXISTS Members (
				Id INTEGER PRIMARY KEY AUTOINCREMENT,
				FullName TEXT NOT NULL,
				PhoneNumber TEXT NOT NULL,
				Plan INTEGER NOT NULL,
				StartDate TEXT NOT NULL,
				EndDate TEXT NOT NULL,
				CreatedAt TEXT NOT NULL,
				IsCanceled INTEGER NOT NULL DEFAULT 0,
				CanceledAt TEXT NULL
			);
			""";

		command.ExecuteNonQuery();
		AddColumnIfMissing(connection, "Members", "IsCanceled", "INTEGER NOT NULL DEFAULT 0");
		AddColumnIfMissing(connection, "Members", "CanceledAt", "TEXT NULL");
		AddColumnIfMissing(connection, "Members", "PlanId", "INTEGER NOT NULL DEFAULT 0");
		AddColumnIfMissing(connection, "Members", "PlanName", "TEXT NOT NULL DEFAULT ''");
	}

	private void AddColumnIfMissing(SqliteConnection connection, string tableName, string columnName, string columnDefinition)
	{
		if (ColumnExists(connection, tableName, columnName))
		{
			return;
		}

		using var command = connection.CreateCommand();
		command.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
		command.ExecuteNonQuery();
	}

	private static bool ColumnExists(SqliteConnection connection, string tableName, string columnName)
	{
		using var command = connection.CreateCommand();
		command.CommandText = $"PRAGMA table_info({tableName});";

		using var reader = command.ExecuteReader();
		while (reader.Read())
		{
			if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}

		return false;
	}

	private void SeedMembersIfEmpty()
	{
		using var connection = OpenConnection();

		using var countCommand = connection.CreateCommand();
		countCommand.CommandText = "SELECT COUNT(*) FROM Members;";

		var memberCount = Convert.ToInt32(countCommand.ExecuteScalar(), CultureInfo.InvariantCulture);
		if (memberCount > 0)
		{
			return;
		}

		var plans = planService.GetAllPlans();
		var monthlyPlan = plans.FirstOrDefault(p => p.PeriodName == "شهري");
		var quarterlyPlan = plans.FirstOrDefault(p => p.PeriodName == "ربع سنوي");

		var planId1 = monthlyPlan?.Id ?? 0;
		var planId3 = quarterlyPlan?.Id ?? 0;
		var planName1 = monthlyPlan?.Name ?? "شهري";
		var planName3 = quarterlyPlan?.Name ?? "ربع سنوي";

		InsertSeedMember(connection, "أحمد حسن", "01012345678", planId1, planName1, DateTime.Today.AddDays(-8));
		InsertSeedMember(connection, "منى علي", "01176543210", planId3, planName3, DateTime.Today.AddDays(-70));
		InsertSeedMember(connection, "عمر سمير", "01211112222", planId1, planName1, DateTime.Today.AddDays(-28));
	}

	private void InsertSeedMember(SqliteConnection connection, string fullName, string phoneNumber, int planId, string planName, DateTime startDate)
	{
		using var command = connection.CreateCommand();
		var plan = planService.GetPlanById(planId);
		var durationDays = plan is not null ? GetPeriodDurationDays(plan.Period) : 30;
		var endDate = startDate.Date.AddDays(durationDays);

		command.CommandText = """
			INSERT INTO Members (FullName, PhoneNumber, Plan, PlanId, PlanName, StartDate, EndDate, CreatedAt, IsCanceled, CanceledAt)
			VALUES ($fullName, $phoneNumber, $plan, $planId, $planName, $startDate, $endDate, $createdAt, 0, NULL);
			""";

		command.Parameters.AddWithValue("$fullName", fullName);
		command.Parameters.AddWithValue("$phoneNumber", phoneNumber);
		command.Parameters.AddWithValue("$plan", (int)MembershipPlan.Monthly);
		command.Parameters.AddWithValue("$planId", planId);
		command.Parameters.AddWithValue("$planName", planName);
		command.Parameters.AddWithValue("$startDate", ToDatabaseDate(startDate.Date));
		command.Parameters.AddWithValue("$endDate", ToDatabaseDate(endDate));
		command.Parameters.AddWithValue("$createdAt", ToDatabaseDate(DateTime.Now));
		command.ExecuteNonQuery();
	}

	private List<Member> LoadMembers()
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT Id, FullName, PhoneNumber, Plan, PlanId, PlanName, StartDate, EndDate, CreatedAt, IsCanceled, CanceledAt
			FROM Members
			ORDER BY Id DESC;
			""";

		using var reader = command.ExecuteReader();
		var members = new List<Member>();

		while (reader.Read())
		{
			members.Add(new Member
			{
				Id = reader.GetInt32(0),
				FullName = reader.GetString(1),
				PhoneNumber = reader.GetString(2),
				Plan = (MembershipPlan)reader.GetInt32(3),
				PlanId = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
				PlanName = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
				StartDate = FromDatabaseDate(reader.GetString(6)),
				EndDate = FromDatabaseDate(reader.GetString(7)),
				CreatedAt = FromDatabaseDate(reader.GetString(8)),
				IsCanceled = reader.GetInt32(9) == 1,
				CanceledAt = reader.IsDBNull(10) ? null : FromDatabaseDate(reader.GetString(10))
			});
		}

		return members;
	}

	private SqliteConnection OpenConnection()
	{
		var connection = new SqliteConnection(connectionString);
		connection.Open();
		return connection;
	}

	private static bool ShouldSearchByExactMemberId(string search, out int memberId)
	{
		memberId = 0;

		return !string.IsNullOrWhiteSpace(search)
			&& !search.StartsWith('0')
			&& int.TryParse(search, NumberStyles.None, CultureInfo.InvariantCulture, out memberId)
			&& memberId > 0;
	}

	private static bool MatchesText(Member member, string search)
	{
		return string.IsNullOrWhiteSpace(search)
			|| member.FullName.Contains(search, StringComparison.OrdinalIgnoreCase)
			|| member.PhoneNumber.Contains(search, StringComparison.OrdinalIgnoreCase)
			|| member.PlanName.Contains(search, StringComparison.OrdinalIgnoreCase)
			|| GetStatusName(GetStatus(member)).Contains(search, StringComparison.OrdinalIgnoreCase);
	}

	private static MemberListItem CreateListItem(Member member)
	{
		var status = GetStatus(member);

		return new MemberListItem
		{
			MemberId = member.Id,
			MemberIdText = $"رقم العضوية: {member.Id}",
			Name = member.FullName,
			Phone = member.PhoneNumber,
			Plan = member.PlanName,
			EndDateText = $"ينتهي في {member.EndDate:dd MMMM yyyy}",
			Status = GetStatusName(status),
			StatusColorHex = GetStatusColorHex(status),
			CanCheckIn = status is MembershipStatus.Active or MembershipStatus.RenewSoon
		};
	}

	private static MembershipStatus GetStatus(Member member)
	{
		if (member.IsCanceled)
		{
			return MembershipStatus.Canceled;
		}

		if (member.EndDate < DateTime.Today)
		{
			return MembershipStatus.Expired;
		}

		return member.EndDate <= DateTime.Today.AddDays(7)
			? MembershipStatus.RenewSoon
			: MembershipStatus.Active;
	}

	private static string GetStatusName(MembershipStatus status)
	{
		return status switch
		{
			MembershipStatus.Canceled => "ملغي",
			MembershipStatus.Expired => "منتهي",
			MembershipStatus.RenewSoon => "تجديد قريب",
			_ => "نشط"
		};
	}

	private static string GetStatusColorHex(MembershipStatus status)
	{
		return status switch
		{
			MembershipStatus.Canceled => "#6B7280",
			MembershipStatus.Expired => "#C2410C",
			MembershipStatus.RenewSoon => "#B7791F",
			_ => "#22A06B"
		};
	}

	private static string GetRemainingDaysText(Member member)
	{
		if (member.IsCanceled)
		{
			return "تم إلغاء العضوية";
		}

		var remainingDays = (member.EndDate.Date - DateTime.Today).Days;

		if (remainingDays < 0)
		{
			return $"منتهي منذ {Math.Abs(remainingDays)} يوم";
		}

		if (remainingDays == 0)
		{
			return "ينتهي اليوم";
		}

		return $"متبقي {remainingDays} يوم";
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

	private static string ToDatabaseDate(DateTime date)
	{
		return date.ToString("O", CultureInfo.InvariantCulture);
	}

	private static DateTime FromDatabaseDate(string date)
	{
		return DateTime.Parse(date, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
	}
}
