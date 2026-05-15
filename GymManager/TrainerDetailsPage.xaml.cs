namespace GymManager.MauiView;

using GymManager.Business.Services;

[QueryProperty(nameof(TrainerId), "trainerId")]
public partial class TrainerDetailsPage : ContentPage
{
	private readonly TrainerService trainerService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));

	private int trainerId;

	public TrainerDetailsPage()
	{
		InitializeComponent();
	}

	public string TrainerId
	{
		set
		{
			if (int.TryParse(value, out var parsedId))
			{
				trainerId = parsedId;
				LoadTrainer();
			}
		}
	}

	private void LoadTrainer()
	{
		var details = trainerService.GetTrainerDetails(trainerId);
		BindingContext = details;
		DetailsPanel.IsVisible = details is not null;
		NotFoundPanel.IsVisible = details is null;
	}

	private async void OnActivateClicked(object sender, EventArgs e)
	{
		var confirm = await DisplayAlert(
			"تفعيل المدرب",
			"هل تريد تفعيل هذا المدرب؟",
			"نعم",
			"لا");

		if (!confirm)
		{
			return;
		}

		trainerService.ToggleStatus(trainerId);
		LoadTrainer();
	}

	private async void OnBackClicked(object sender, EventArgs e)
	{
		await Shell.Current.GoToAsync("..");
	}
}
