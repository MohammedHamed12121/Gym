namespace GymManager.Business.Models;

public sealed class MemberMeasurementListItem
{
	public int Id { get; set; }

	public string HeightText { get; set; } = string.Empty;

	public string WeightText { get; set; } = string.Empty;

	public DateTime Date { get; set; }
}