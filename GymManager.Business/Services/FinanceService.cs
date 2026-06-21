namespace GymManager.Business.Services;

using System.Globalization;
using GymManager.Business.Models;
using GymManager.Core.Enums;
using GymManager.Core.Models;
using Microsoft.Data.Sqlite;

public sealed class FinanceService
{
	private readonly string connectionString;

	public FinanceService(string databasePath)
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

	public int AddTransaction(AddFinanceTransactionRequest request)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			INSERT INTO FinanceTransactions (Type, Amount, Category, ReferenceId, ReferenceType, Description, TransactionDate, CreatedAt)
			VALUES ($type, $amount, $category, $referenceId, $referenceType, $description, $transactionDate, $createdAt);
			SELECT last_insert_rowid();
			""";

		command.Parameters.AddWithValue("$type", (int)request.Type);
		command.Parameters.AddWithValue("$amount", request.Amount);
		command.Parameters.AddWithValue("$category", request.Category);
		command.Parameters.AddWithValue("$referenceId", (object?)request.ReferenceId ?? DBNull.Value);
		command.Parameters.AddWithValue("$referenceType", (object?)request.ReferenceType ?? DBNull.Value);
		command.Parameters.AddWithValue("$description", request.Description);
		command.Parameters.AddWithValue("$transactionDate", ToDatabaseDate((request.TransactionDate ?? DateTime.Now).Date));
		command.Parameters.AddWithValue("$createdAt", ToDatabaseDate(DateTime.Now));

		return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
	}

	public IReadOnlyList<FinanceTransactionListItem> SearchTransactions(
		DateTime? fromDate,
		DateTime? toDate,
		TransactionType? type,
		string? category)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		var conditions = new List<string>();
		var parameters = new Dictionary<string, object?>();

		if (fromDate.HasValue)
		{
			conditions.Add("substr(ft.TransactionDate, 1, 10) >= $fromDate");
			parameters["$fromDate"] = fromDate.Value.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		}

		if (toDate.HasValue)
		{
			conditions.Add("substr(ft.TransactionDate, 1, 10) <= $toDate");
			parameters["$toDate"] = toDate.Value.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
		}

		if (type.HasValue)
		{
			conditions.Add("ft.Type = $type");
			parameters["$type"] = (int)type.Value;
		}

		if (!string.IsNullOrWhiteSpace(category))
		{
			conditions.Add("ft.Category = $category");
			parameters["$category"] = category;
		}

		var whereClause = conditions.Count > 0
			? "WHERE " + string.Join(" AND ", conditions)
			: string.Empty;

		command.CommandText = $"""
			SELECT ft.Id, ft.Type, ft.Amount, ft.Category, ft.ReferenceId, ft.ReferenceType, ft.Description, ft.TransactionDate
			FROM FinanceTransactions ft
			{whereClause}
			ORDER BY ft.TransactionDate DESC, ft.Id DESC;
			""";

		foreach (var kvp in parameters)
		{
			command.Parameters.AddWithValue(kvp.Key, kvp.Value ?? DBNull.Value);
		}

		using var reader = command.ExecuteReader();
		var items = new List<FinanceTransactionListItem>();

		while (reader.Read())
		{
			var transactionType = (TransactionType)reader.GetInt32(1);
			var transactionDate = FromDatabaseDate(reader.GetString(7));
			var referenceType = reader.IsDBNull(5) ? null : reader.GetString(5);
			var referenceId = reader.IsDBNull(4) ? (int?)null : reader.GetInt32(4);
			var amount = reader.GetDecimal(2);

			items.Add(new FinanceTransactionListItem
			{
				Id = reader.GetInt32(0),
				TypeText = GetTypeName(transactionType),
				TypeColorHex = GetTypeColorHex(transactionType),
				AmountText = $"{(transactionType == TransactionType.Income ? "+" : "-")}{amount:F2} ج.م",
				Category = reader.GetString(3),
				Description = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
				ReferenceText = referenceType is not null ? $"#{referenceId} {referenceType}" : string.Empty,
				DateText = transactionDate.ToString("yyyy-MM-dd")
			});
		}

		return items;
	}

	public FinanceSummary GetSummary(DateTime fromDate, DateTime toDate)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT
				COALESCE(SUM(CASE WHEN Type = $incomeType THEN Amount ELSE 0 END), 0),
				COALESCE(SUM(CASE WHEN Type = $outgoingType THEN Amount ELSE 0 END), 0)
			FROM FinanceTransactions
			WHERE substr(TransactionDate, 1, 10) >= $fromDate AND substr(TransactionDate, 1, 10) <= $toDate;
			""";

		command.Parameters.AddWithValue("$incomeType", (int)TransactionType.Income);
		command.Parameters.AddWithValue("$outgoingType", (int)TransactionType.Outgoing);
		command.Parameters.AddWithValue("$fromDate", fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
		command.Parameters.AddWithValue("$toDate", toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

		using var reader = command.ExecuteReader();
		if (!reader.Read())
		{
			return new FinanceSummary(0, 0, 0, fromDate.ToString("yyyy-MM-dd"), toDate.ToString("yyyy-MM-dd"));
		}

		var totalIncome = reader.GetDecimal(0);
		var totalOutgoing = reader.GetDecimal(1);

		return new FinanceSummary(
			TotalIncome: totalIncome,
			TotalOutgoing: totalOutgoing,
			NetProfit: totalIncome - totalOutgoing,
			PeriodStart: fromDate.ToString("yyyy-MM-dd"),
			PeriodEnd: toDate.ToString("yyyy-MM-dd"));
	}

	public HashSet<int> GetPaidTrainerIds(DateTime fromDate, DateTime toDate)
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT DISTINCT ReferenceId
			FROM FinanceTransactions
			WHERE ReferenceType = 'Trainer'
			  AND Type = $outgoingType
			  AND substr(TransactionDate, 1, 10) >= $fromDate
			  AND substr(TransactionDate, 1, 10) <= $toDate
			  AND ReferenceId IS NOT NULL;
			""";

		command.Parameters.AddWithValue("$outgoingType", (int)TransactionType.Outgoing);
		command.Parameters.AddWithValue("$fromDate", fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
		command.Parameters.AddWithValue("$toDate", toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

		using var reader = command.ExecuteReader();
		var paidIds = new HashSet<int>();

		while (reader.Read())
		{
			paidIds.Add(reader.GetInt32(0));
		}

		return paidIds;
	}

	public IReadOnlyList<string> GetCategories()
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			SELECT DISTINCT Category FROM FinanceTransactions ORDER BY Category;
			""";

		using var reader = command.ExecuteReader();
		var categories = new List<string>();

		while (reader.Read())
		{
			categories.Add(reader.GetString(0));
		}

		return categories;
	}

	public IReadOnlyList<TrainerListItem> GetAllTrainers()
	{
		return new TrainerService(DatabasePath).GetAllTrainers();
	}

	public TrainerDetails? GetTrainerDetails(int trainerId)
	{
		return new TrainerService(DatabasePath).GetTrainerDetails(trainerId);
	}

	private void InitializeDatabase()
	{
		using var connection = OpenConnection();
		using var command = connection.CreateCommand();

		command.CommandText = """
			CREATE TABLE IF NOT EXISTS FinanceTransactions (
				Id INTEGER PRIMARY KEY AUTOINCREMENT,
				Type INTEGER NOT NULL,
				Amount REAL NOT NULL,
				Category TEXT NOT NULL,
				ReferenceId INTEGER NULL,
				ReferenceType TEXT NULL,
				Description TEXT NOT NULL DEFAULT '',
				TransactionDate TEXT NOT NULL,
				CreatedAt TEXT NOT NULL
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

	private static string GetTypeName(TransactionType type)
	{
		return type switch
		{
			TransactionType.Income => "وارد",
			_ => "صادر"
		};
	}

	private static string GetTypeColorHex(TransactionType type)
	{
		return type switch
		{
			TransactionType.Income => "#22A06B",
			_ => "#C2410C"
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
