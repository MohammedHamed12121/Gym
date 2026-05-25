namespace GymManager.Business.Models;

public sealed record FinanceSummary(
	decimal TotalIncome,
	decimal TotalOutgoing,
	decimal NetProfit,
	string PeriodStart,
	string PeriodEnd);
