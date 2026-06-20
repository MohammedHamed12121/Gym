namespace GymManager.Business.Services;

using System.Globalization;
using GymManager.Business.Models;
using GymManager.Core.Enums;
using GymManager.Core.Models;
using Microsoft.Data.Sqlite;

public sealed class MemberDirectoryService
{
	private readonly string connectionString;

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

		InitializeDatabase();
	}

	public string DatabasePath { get; }

	public int AddMember(AddMemberRequest request)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			INSERT INTO Members (FullName, PhoneNumber, DateOfBirth, CreatedAt)
			VALUES ($fullName, $phoneNumber, $dateOfBirth, $createdAt);
			SELECT last_insert_rowid();
			""";

		command.Parameters.AddWithValue("$fullName", request.FullName.Trim());
		command.Parameters.AddWithValue("$phoneNumber", request.PhoneNumber.Trim());
		command.Parameters.AddWithValue("$dateOfBirth", request.DateOfBirth.HasValue ? ToDatabaseDate(request.DateOfBirth.Value.Date) : (object)DBNull.Value);
		command.Parameters.AddWithValue("$createdAt", ToDatabaseDate(DateTime.Now));

		return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
	}

	public void UpdateMember(int memberId, string fullName, string phoneNumber, DateTime? dateOfBirth)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			UPDATE Members
			SET FullName = $fullName,
				PhoneNumber = $phoneNumber,
				DateOfBirth = $dateOfBirth
			WHERE Id = $id;
			""";

		command.Parameters.AddWithValue("$id", memberId);
		command.Parameters.AddWithValue("$fullName", fullName.Trim());
		command.Parameters.AddWithValue("$phoneNumber", phoneNumber.Trim());
		command.Parameters.AddWithValue("$dateOfBirth", dateOfBirth.HasValue ? ToDatabaseDate(dateOfBirth.Value.Date) : (object)DBNull.Value);
		command.ExecuteNonQuery();
	}

	public int AddMeasurement(int memberId, decimal height, decimal weight)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			INSERT INTO MemberMeasurements (MemberId, Height, Weight, CreatedAt)
			VALUES ($memberId, $height, $weight, $createdAt);
			SELECT last_insert_rowid();
			""";

		command.Parameters.AddWithValue("$memberId", memberId);
		command.Parameters.AddWithValue("$height", height);
		command.Parameters.AddWithValue("$weight", weight);
		command.Parameters.AddWithValue("$createdAt", ToDatabaseDate(DateTime.Now));

		return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
	}

	public IReadOnlyList<MemberMeasurementListItem> GetMeasurementHistory(int memberId)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT Id, Height, Weight, CreatedAt
			FROM MemberMeasurements
			WHERE MemberId = $memberId
			ORDER BY CreatedAt DESC;
			""";

		command.Parameters.AddWithValue("$memberId", memberId);

		using var reader = command.ExecuteReader();
		var items = new List<MemberMeasurementListItem>();

		while (reader.Read())
		{
			items.Add(new MemberMeasurementListItem
			{
				Id = reader.GetInt32(0),
				HeightText = $"{reader.GetDecimal(1):F1} سم",
				WeightText = $"{reader.GetDecimal(2):F1} كجم",
				Date = FromDatabaseDate(reader.GetString(3))
			});
		}

		return items;
	}

	public string GetMemberName(int memberId)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT FullName FROM Members WHERE Id = $id;
			""";

		command.Parameters.AddWithValue("$id", memberId);

		var result = command.ExecuteScalar();
		return result as string ?? string.Empty;
	}

	public IReadOnlyList<MemberListItem> SearchMembers(string? searchText)
	{
		var search = searchText?.Trim() ?? string.Empty;

		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		var whereClause = string.Empty;
		if (!string.IsNullOrWhiteSpace(search))
		{
			if (int.TryParse(search, NumberStyles.None, CultureInfo.InvariantCulture, out var memberId) && memberId > 0 && !search.StartsWith('0'))
			{
				whereClause = "WHERE m.Id = $searchId";
				command.Parameters.AddWithValue("$searchId", memberId);
			}
			else
			{
				whereClause = "WHERE m.FullName LIKE $search";
				command.Parameters.AddWithValue("$search", $"%{search}%");
			}
		}

		command.CommandText = $"""
			SELECT m.Id, m.FullName, m.PhoneNumber,
				   s.PlanId, COALESCE(p.Name, ''), s.ActivatedAt, s.FinishedDate
			FROM Members m
			LEFT JOIN (
				SELECT s1.MemberId, s1.PlanId, s1.ActivatedAt, s1.FinishedDate
				FROM Subscriptions s1
				INNER JOIN (
					SELECT MemberId, MAX(Id) AS MaxId
					FROM Subscriptions
					GROUP BY MemberId
				) s2 ON s2.MaxId = s1.Id
			) s ON s.MemberId = m.Id
			LEFT JOIN Plans p ON p.Id = s.PlanId
			{whereClause}
			ORDER BY m.Id DESC
			LIMIT 30;
			""";

		using var reader = command.ExecuteReader();
		var items = new List<MemberListItem>();

		while (reader.Read())
		{
			var memberId = reader.GetInt32(0);
			var hasSubscription = !reader.IsDBNull(3);

			SubscriptionStatus status = SubscriptionStatus.Active;
			if (hasSubscription)
			{
				var finishedDate = FromDatabaseDate(reader.GetString(6));
				status = CalculateSubscriptionStatus(finishedDate);
			}

			items.Add(new MemberListItem
			{
				MemberId = memberId,
				MemberIdText = memberId.ToString(CultureInfo.InvariantCulture),
				Name = reader.GetString(1),
				Phone = reader.GetString(2),
				Plan = hasSubscription ? reader.GetString(4) : "بدون اشتراك",
				EndDateText = hasSubscription
					? $"ينتهي في {FromDatabaseDate(reader.GetString(6)):dd MMMM yyyy}"
					: string.Empty,
				Status = hasSubscription ? GetStatusName(status) : "بدون اشتراك",
				StatusColorHex = hasSubscription ? GetStatusColorHex(status) : "#6B7280",
				CanCheckIn = hasSubscription
			});
		}

		return items;
	}

	public MemberDetails? GetMemberDetails(int memberId)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT m.Id, m.FullName, m.PhoneNumber, m.DateOfBirth, m.CreatedAt,
				   mm.Height, mm.Weight
			FROM Members m
			LEFT JOIN (
				SELECT MemberId, Height, Weight, MAX(Id) AS MaxId
				FROM MemberMeasurements
				GROUP BY MemberId
			) mm ON mm.MemberId = m.Id
			WHERE m.Id = $id;
			""";

		command.Parameters.AddWithValue("$id", memberId);

		using var reader = command.ExecuteReader();
		if (!reader.Read())
		{
			return null;
		}

		var dateOfBirth = reader.IsDBNull(3) ? (DateTime?)null : FromDatabaseDate(reader.GetString(3));
		var height = reader.IsDBNull(5) ? (decimal?)null : reader.GetDecimal(5);
		var weight = reader.IsDBNull(6) ? (decimal?)null : reader.GetDecimal(6);

		var ageText = dateOfBirth.HasValue
			? CalculateAge(dateOfBirth.Value)
			: string.Empty;

		var dateOfBirthText = dateOfBirth.HasValue
			? dateOfBirth.Value.ToString("dd MMMM yyyy")
			: string.Empty;

		return new MemberDetails(
			MemberId: reader.GetInt32(0),
			MemberIdText: reader.GetInt32(0).ToString(CultureInfo.InvariantCulture),
			Name: reader.GetString(1),
			Phone: reader.GetString(2),
			DateOfBirthText: dateOfBirthText,
			AgeText: ageText,
			CurrentHeightText: height.HasValue ? $"{height.Value:F1} سم" : string.Empty,
			CurrentWeightText: weight.HasValue ? $"{weight.Value:F1} كجم" : string.Empty,
			CreatedAtText: FromDatabaseDate(reader.GetString(4)).ToString("dd MMMM yyyy", CultureInfo.CurrentCulture));
	}

	public DashboardSummary GetDashboardSummary()
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT FinishedDate FROM Subscriptions;
			""";

		using var reader = command.ExecuteReader();
		var active = 0;
		var aboutToFinish = 0;
		var finished = 0;
		var today = DateTime.Today;

		while (reader.Read())
		{
			var finishedDate = FromDatabaseDate(reader.GetString(0));

			if (finishedDate < today)
			{
				finished++;
			}
			else if (finishedDate <= today.AddDays(7))
			{
				aboutToFinish++;
			}
			else
			{
				active++;
			}
		}

		return new DashboardSummary(
			ActiveSubscriptions: active,
			AboutToFinishSubscriptions: aboutToFinish,
			TodayCheckIns: new AttendanceService(DatabasePath).GetTodayCheckInCount(),
			FinishedSubscriptions: finished);
	}

	public void ClearAllData()
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			DELETE FROM Attendance;
			DELETE FROM Subscriptions;
			DELETE FROM MemberMeasurements;
			DELETE FROM Members;
			DELETE FROM Trainers;
			DELETE FROM Plans;
			DELETE FROM PlanTypes;
			""";

		command.ExecuteNonQuery();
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

		validationMessage = string.Empty;
		return true;
	}

	public bool IsValidUpdateMemberRequest(string fullName, string phoneNumber, out string validationMessage)
	{
		if (string.IsNullOrWhiteSpace(fullName))
		{
			validationMessage = "اسم العضو مطلوب.";
			return false;
		}

		if (string.IsNullOrWhiteSpace(phoneNumber))
		{
			validationMessage = "رقم الهاتف مطلوب.";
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
				CreatedAt TEXT NOT NULL
			);
			""";

		command.ExecuteNonQuery();

		command.CommandText = """
			CREATE TABLE IF NOT EXISTS MemberMeasurements (
				Id INTEGER PRIMARY KEY AUTOINCREMENT,
				MemberId INTEGER NOT NULL,
				Height REAL NOT NULL,
				Weight REAL NOT NULL,
				CreatedAt TEXT NOT NULL
			);
			""";

		command.ExecuteNonQuery();

		command.CommandText = """
			CREATE TABLE IF NOT EXISTS PlanTypes (
				Id INTEGER PRIMARY KEY AUTOINCREMENT,
				Name TEXT NOT NULL,
				Status INTEGER NOT NULL DEFAULT 1,
				CreatedAt TEXT NOT NULL
			);
			""";

		command.ExecuteNonQuery();

		command.CommandText = """
			CREATE TABLE IF NOT EXISTS Plans (
				Id INTEGER PRIMARY KEY AUTOINCREMENT,
				Name TEXT NOT NULL,
				Description TEXT NOT NULL,
				Price REAL NOT NULL,
				Period INTEGER NOT NULL DEFAULT 1,
				PlanTypeId INTEGER NOT NULL,
				Status INTEGER NOT NULL DEFAULT 1,
				CreatedAt TEXT NOT NULL
			);
			""";

		command.ExecuteNonQuery();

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

		command.CommandText = """
			CREATE TABLE IF NOT EXISTS Attendance (
				Id INTEGER PRIMARY KEY AUTOINCREMENT,
				MemberId INTEGER NOT NULL,
				MemberName TEXT NOT NULL,
				AttendDateTime TEXT NOT NULL,
				AttendDay INTEGER NOT NULL,
				AttendMonth INTEGER NOT NULL,
				AttendYear INTEGER NOT NULL,
				PlayType TEXT NOT NULL,
				Status TEXT NOT NULL DEFAULT 'نشط',
				SubscriptionId INTEGER NULL
			);
			""";

		command.ExecuteNonQuery();

		try
		{
			using var alterCommand = connection.CreateCommand();
			alterCommand.CommandText = "ALTER TABLE Members ADD COLUMN DateOfBirth TEXT NULL;";
			alterCommand.ExecuteNonQuery();
		}
		catch (SqliteException)
		{
		}

		if (OldMemberColumnsExist(connection))
		{
			MigrateOldMemberColumns(connection);
		}
	}

	private static bool OldMemberColumnsExist(SqliteConnection connection)
	{
		using var command = connection.CreateCommand();
		command.CommandText = "PRAGMA table_info(Members);";
		using var reader = command.ExecuteReader();
		while (reader.Read())
		{
			if (string.Equals(reader.GetString(1), "Plan", StringComparison.OrdinalIgnoreCase))
				return true;
		}
		return false;
	}

	private static void MigrateOldMemberColumns(SqliteConnection connection)
	{
		var oldColumns = new[] { "Plan", "StartDate", "EndDate", "IsCanceled", "CanceledAt", "PlanId", "PlanName", "TrainerId", "TrainerName" };
		foreach (var col in oldColumns)
		{
			try
			{
				using var cmd = connection.CreateCommand();
				cmd.CommandText = $"ALTER TABLE Members DROP COLUMN {col};";
				cmd.ExecuteNonQuery();
			}
			catch (SqliteException)
			{
			}
		}
	}

	private SqliteConnection OpenConnection()
	{
		var connection = new SqliteConnection(connectionString);
		connection.Open();
		return connection;
	}

	private static string CalculateAge(DateTime dateOfBirth)
	{
		var today = DateTime.Today;
		var age = today.Year - dateOfBirth.Year;
		if (dateOfBirth.Date > today.AddYears(-age))
		{
			age--;
		}
		return $"{age} سنة";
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
		return DateTime.Parse(date, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
	}
}