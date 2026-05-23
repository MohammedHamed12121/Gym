namespace GymManager.Business.Models;

public sealed record MemberDetails(
	int MemberId,
	string MemberIdText,
	string Name,
	string Phone,
	string CreatedAtText);
