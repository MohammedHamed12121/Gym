namespace GymManager.Business.Models;

using GymManager.Core.Enums;

public sealed record AddFinanceTransactionRequest(
	TransactionType Type,
	decimal Amount,
	string Category,
	int? ReferenceId = null,
	string? ReferenceType = null,
	string Description = "",
	DateTime? TransactionDate = null);
