namespace GymManager.Business.Models;

public sealed record DashboardSummary(
	int ActiveSubscriptions,
	int AboutToFinishSubscriptions,
	int TodayCheckIns,
	int FinishedSubscriptions);
