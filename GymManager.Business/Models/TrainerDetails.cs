namespace GymManager.Business.Models;

public sealed record TrainerDetails(
	int Id,
	string IdText,
	string Name,
	string YearsOfExperienceText,
	string StartAtText,
	string ActiveAtText,
	string Status,
	string StatusColorHex,
	string SalaryTypeText,
	string SalaryTotalText,
	string SalaryPerMonthText,
	string SalaryPerMemberText,
	string Members,
	string MembersCountText,
	string Experiences,
	string Courses,
	string PlanTypeName,
	bool CanActivate);
