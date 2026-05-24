namespace GymManager.Core.Models;

public sealed class MemberMeasurement
{
	public int Id { get; set; }

	public int MemberId { get; set; }

	public decimal Height { get; set; }

	public decimal Weight { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.Now;
}