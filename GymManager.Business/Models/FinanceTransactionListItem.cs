namespace GymManager.Business.Models;

public sealed class FinanceTransactionListItem
{
	public int Id { get; set; }

	public string TypeText { get; set; } = string.Empty;

	public string TypeColorHex { get; set; } = string.Empty;

	public string AmountText { get; set; } = string.Empty;

	public string Category { get; set; } = string.Empty;

	public string Description { get; set; } = string.Empty;

	public string ReferenceText { get; set; } = string.Empty;

	public string DateText { get; set; } = string.Empty;
}
