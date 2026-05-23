namespace GymManager.Business.Models;

public sealed record AddSubscriptionRequest(
	int MemberId,
	int PlanId,
	DateTime ActivatedAt,
	int? TrainerId = null);
