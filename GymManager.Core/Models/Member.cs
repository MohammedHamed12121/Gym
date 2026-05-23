namespace GymManager.Core.Models;

public sealed class Member
{
	public int Id { get; set; }

	public string FullName { get; set; } = string.Empty;

	public string PhoneNumber { get; set; } = string.Empty;

	public decimal? Height { get; set; }

	public decimal? Weight { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.Now;
}
