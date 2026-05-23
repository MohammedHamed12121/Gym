namespace GymManager.Business.Models;

public sealed record SubscriptionDetails(
	int Id,
	int MemberId,
	string MemberName,
	string PlanName,
	string PlanTypeName,
	string TrainerName,
	string PriceText,
	string CreatedAtText,
	string ActivatedAtText,
	string FinishedDateText,
	string Status,
	string StatusColorHex,
	bool CanReactivate);
