namespace GymManager.Business.Models;

public sealed class TrainerListItem
{
	public int Id { get; set; }

	public string IdText { get; set; } = string.Empty;

	public string Name { get; set; } = string.Empty;

	public string YearsOfExperienceText { get; set; } = string.Empty;

	public string SalaryTypeText { get; set; } = string.Empty;

	public string SalaryTotalText { get; set; } = string.Empty;

	public string MemberCount { get; set; } = string.Empty;

	public string Status { get; set; } = string.Empty;

	public string StatusColorHex { get; set; } = string.Empty;

	public bool IsActive { get; set; }

	public int PlanTypeId { get; set; }

	public string PlanTypeName { get; set; } = string.Empty;

	public string PaymentDayText { get; set; } = string.Empty;

	public bool IsPaidThisMonth { get; set; }

	public string PaymentStatusText { get; set; } = string.Empty;

	public string PaymentStatusColor { get; set; } = string.Empty;
}
