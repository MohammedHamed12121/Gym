namespace GymManager.Core.Models;

using GymManager.Core.Enums;

public sealed class FinanceTransaction
{
	public int Id { get; set; }

	public TransactionType Type { get; set; }

	public decimal Amount { get; set; }

	public string Category { get; set; } = string.Empty;

	public int? ReferenceId { get; set; }

	public string? ReferenceType { get; set; }

	public string Description { get; set; } = string.Empty;

	public DateTime TransactionDate { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.Now;
}
