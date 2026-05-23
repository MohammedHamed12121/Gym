namespace GymManager.Core.Models;

using GymManager.Core.Enums;

public sealed class Subscription
{
	public int Id { get; set; }

	public int MemberId { get; set; }

	public int PlanId { get; set; }

	public int? TrainerId { get; set; }

	public decimal Price { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.Now;

	public DateTime ActivatedAt { get; set; }

	public DateTime FinishedDate { get; set; }

	public SubscriptionStatus Status { get; set; }
}
