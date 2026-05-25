namespace GymManager.Core.Models;

using GymManager.Core.Enums;

public sealed class Trainer
{
	public int Id { get; set; }

	public string Name { get; set; } = string.Empty;

	public string Members { get; set; } = string.Empty;

	public string Experiences { get; set; } = string.Empty;

	public string Courses { get; set; } = string.Empty;

	public int YearsOfExperience { get; set; }

	public DateTime StartAt { get; set; }

	public TrainerStatus Status { get; set; }

	public DateTime? ActiveAt { get; set; }

	public decimal SalaryPerMonth { get; set; }

	public decimal SalaryPerMember { get; set; }

	public SalaryType SalaryType { get; set; }

	public int PlanTypeId { get; set; }

	public int PaymentDay { get; set; } = DateTime.DaysInMonth(DateTime.Now.Year, DateTime.Now.Month);

	public DateTime CreatedAt { get; set; } = DateTime.Now;
}
