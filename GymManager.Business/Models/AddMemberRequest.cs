namespace GymManager.Business.Models;

public sealed record AddMemberRequest(
	string FullName,
	string PhoneNumber,
	DateTime? DateOfBirth = null);