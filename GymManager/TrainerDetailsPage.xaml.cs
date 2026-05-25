namespace GymManager.MauiView;

using GymManager.Business.Models;
using GymManager.Business.Services;
using GymManager.Core.Enums;

[QueryProperty(nameof(TrainerId), "trainerId")]
public partial class TrainerDetailsPage : ContentPage
{
	private readonly TrainerService trainerService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly FinanceService financeService = new(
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

	private async void OnPaySalaryClicked(object sender, EventArgs e)
	{
		var details = trainerService.GetTrainerDetails(trainerId);
		if (details is null)
		{
			return;
		}

		var confirm = await DisplayAlert(
			"صرف الراتب",
			$"هل تريد صرف راتب {details.SalaryTotalText} للمدرب {details.Name}؟",
			"نعم",
			"لا");

		if (!confirm)
		{
			return;
		}

		financeService.AddTransaction(new AddFinanceTransactionRequest(
			Type: TransactionType.Outgoing,
			Amount: details.SalaryTotal,
			Category: "راتب مدرب",
			ReferenceId: trainerId,
			ReferenceType: "Trainer",
			Description: $"راتب المدرب {details.Name}",
			TransactionDate: DateTime.Today));

		await DisplayAlert("تم", $"تم صرف راتب المدرب {details.Name} بقيمة {details.SalaryTotalText}.", "حسناً");

		LoadTrainer();
	}

	private async void OnBackClicked(object sender, EventArgs e)
	{
		await Shell.Current.GoToAsync("..");
	}
}
