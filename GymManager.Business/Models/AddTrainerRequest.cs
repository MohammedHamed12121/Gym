namespace GymManager.Business.Models;

using GymManager.Core.Enums;

public sealed record AddTrainerRequest(
	string Name,
	int YearsOfExperience,
	DateTime StartAt,
	SalaryType SalaryType,
	decimal SalaryPerMonth,
	decimal SalaryPerMember,
	string? Experiences,
	string? Courses,
	int PlanTypeId,
	int PaymentDay = 0);
