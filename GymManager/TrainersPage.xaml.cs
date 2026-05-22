namespace GymManager.MauiView;

using System.Collections.ObjectModel;
using GymManager.Business.Models;
using GymManager.Business.Services;
using GymManager.Core.Enums;

public partial class TrainersPage : ContentPage
{
	private readonly TrainerService trainerService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly ObservableCollection<TrainerListItem> trainerItems = [];
	private readonly List<TrainerListItem> allTrainers = [];

	public TrainersPage()
	{
		InitializeComponent();
		TrainersCollection.ItemsSource = trainerItems;
		LoadSalaryTypes();
		StartDatePicker.Date = DateTime.Today;
		RefreshTrainers();
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		RefreshTrainers();
	}

	private void LoadSalaryTypes()
	{
		SalaryTypePicker.ItemsSource = new List<SalaryTypeItem>
		{
			new((int)SalaryType.Monthly, "شهري"),
			new((int)SalaryType.PerMember, "لكل عضو"),
			new((int)SalaryType.MonthlyPlusPerMember, "شهري + لكل عضو")
		};
		SalaryTypePicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		SalaryTypePicker.SelectedIndex = 0;
		UpdateSalaryFieldsVisibility();
	}

	private void OnSalaryTypeChanged(object? sender, EventArgs e)
	{
		UpdateSalaryFieldsVisibility();
	}

	private void UpdateSalaryFieldsVisibility()
	{
		var salaryType = SalaryTypePicker.SelectedIndex >= 0
			? (SalaryType)(SalaryTypePicker.SelectedItem as SalaryTypeItem)!.Id
			: SalaryType.Monthly;

		SalaryPerMonthSection.IsVisible = salaryType is SalaryType.Monthly or SalaryType.MonthlyPlusPerMember;
		SalaryPerMemberSection.IsVisible = salaryType is SalaryType.PerMember or SalaryType.MonthlyPlusPerMember;
	}

	private void OnAddTrainerClicked(object sender, EventArgs e)
	{
		FormMessageLabel.Text = string.Empty;
		FormMessageLabel.TextColor = Color.FromArgb("#C2410C");

		if (!int.TryParse(YearsEntry.Text?.Trim(), out var years))
		{
			FormMessageLabel.Text = "سنوات الخبرة يجب أن تكون رقماً صحيحاً.";
			return;
		}

		var salaryType = SalaryTypePicker.SelectedIndex >= 0
			? (SalaryType)(SalaryTypePicker.SelectedItem as SalaryTypeItem)!.Id
			: SalaryType.Monthly;

		decimal salaryPerMonth = 0;
		if (salaryType is SalaryType.Monthly or SalaryType.MonthlyPlusPerMember)
		{
			if (!decimal.TryParse(SalaryPerMonthEntry.Text?.Trim(), out salaryPerMonth))
			{
				FormMessageLabel.Text = "الراتب الشهري يجب أن يكون رقماً.";
				return;
			}
		}

		decimal salaryPerMember = 0;
		if (salaryType is SalaryType.PerMember or SalaryType.MonthlyPlusPerMember)
		{
			if (!decimal.TryParse(SalaryPerMemberEntry.Text?.Trim(), out salaryPerMember))
			{
				FormMessageLabel.Text = "راتب العضو يجب أن يكون رقماً.";
				return;
			}
		}

		var experiences = ExperiencesEditor.Text?.Trim();
		var courses = CoursesEditor.Text?.Trim();

		var request = new AddTrainerRequest(
			Name: NameEntry.Text?.Trim() ?? string.Empty,
			YearsOfExperience: years,
			StartAt: StartDatePicker.Date,
			SalaryType: salaryType,
			SalaryPerMonth: salaryPerMonth,
			SalaryPerMember: salaryPerMember,
			Experiences: string.IsNullOrWhiteSpace(experiences) ? null : experiences,
			Courses: string.IsNullOrWhiteSpace(courses) ? null : courses);

		if (!trainerService.IsValidAddTrainerRequest(request, out var validationMessage))
		{
			FormMessageLabel.Text = validationMessage;
			return;
		}

		trainerService.AddTrainer(request);
		RefreshTrainers();
		ClearForm();

		FormMessageLabel.TextColor = Color.FromArgb("#22A06B");
		FormMessageLabel.Text = "تمت إضافة المدرب.";
	}

	private void OnTrainerSearchTextChanged(object sender, TextChangedEventArgs e)
	{
		var search = e.NewTextValue?.Trim() ?? string.Empty;
		trainerItems.Clear();
		foreach (var item in allTrainers)
		{
			if (string.IsNullOrWhiteSpace(search))
			{
				trainerItems.Add(item);
			}
			else if (item.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
					 item.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase))
			{
				trainerItems.Add(item);
			}
		}
	}

	private async void OnTrainerSelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (e.CurrentSelection.FirstOrDefault() is not TrainerListItem trainer)
		{
			return;
		}

		((CollectionView)sender).SelectedItem = null;
		await Shell.Current.GoToAsync($"{nameof(TrainerDetailsPage)}?trainerId={trainer.Id}");
	}

	private void RefreshTrainers()
	{
		allTrainers.Clear();
		allTrainers.AddRange(trainerService.GetAllTrainers());
		TrainerSearchBar.Text = string.Empty;
		trainerItems.Clear();
		foreach (var item in allTrainers)
		{
			trainerItems.Add(item);
		}
	}

	private void ClearForm()
	{
		NameEntry.Text = string.Empty;
		YearsEntry.Text = string.Empty;
		ExperiencesEditor.Text = string.Empty;
		CoursesEditor.Text = string.Empty;
		SalaryPerMonthEntry.Text = string.Empty;
		SalaryPerMemberEntry.Text = string.Empty;
		SalaryTypePicker.SelectedIndex = 0;
		StartDatePicker.Date = DateTime.Today;
	}

	private sealed record SalaryTypeItem(int Id, string Name);
}
