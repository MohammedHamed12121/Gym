namespace GymManager.Business.Models;

public sealed record AddMemberRequest(
	string FullName,
	string PhoneNumber,
	decimal? Height = null,
	decimal? Weight = null);
