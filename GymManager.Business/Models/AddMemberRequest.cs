namespace GymManager.Business.Models;

public sealed record AddMemberRequest(
	string FullName,
	string PhoneNumber,
	int PlanId,
	string PlanName,
	DateTime StartDate,
	int? TrainerId = null);
