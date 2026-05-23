namespace GymManager.Business.Models;

public sealed class SubscriptionListItem
{
	public int Id { get; set; }

	public int MemberId { get; set; }

	public string MemberName { get; set; } = string.Empty;

	public string PlanName { get; set; } = string.Empty;

	public string PlanTypeName { get; set; } = string.Empty;

	public string TrainerName { get; set; } = string.Empty;

	public string PriceText { get; set; } = string.Empty;

	public string ActivatedAtText { get; set; } = string.Empty;

	public string FinishedDateText { get; set; } = string.Empty;

	public string Status { get; set; } = string.Empty;

	public string StatusColorHex { get; set; } = string.Empty;

	public bool CanReactivate { get; set; }

	public bool HasAttendedToday { get; set; }

	public bool CanCheckIn { get; set; }
}
