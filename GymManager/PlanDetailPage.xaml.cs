namespace GymManager.MauiView;

using GymManager.Business.Services;

[QueryProperty(nameof(PlanId), "planId")]
public partial class PlanDetailPage : ContentPage
{
	private readonly PlanService planService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));

	private int planId;

	public PlanDetailPage()
	{
		InitializeComponent();
	}

	public string PlanId
	{
		set
		{
			if (int.TryParse(value, out var parsedId))
			{
				planId = parsedId;
				LoadPlan();
			}
		}
	}

	private void LoadPlan()
	{
		var details = planService.GetPlanDetails(planId);
		BindingContext = details;
		DetailsPanel.IsVisible = details is not null;
		NotFoundPanel.IsVisible = details is null;
	}

	private async void OnBackClicked(object sender, EventArgs e)
	{
		await Shell.Current.GoToAsync("..");
	}
}
