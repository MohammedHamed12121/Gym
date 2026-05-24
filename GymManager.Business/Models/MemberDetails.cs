namespace GymManager.Business.Models;

public sealed record MemberDetails(
	int MemberId,
	string MemberIdText,
	string Name,
	string Phone,
	string DateOfBirthText,
	string AgeText,
	string CurrentHeightText,
	string CurrentWeightText,
	string CreatedAtText);