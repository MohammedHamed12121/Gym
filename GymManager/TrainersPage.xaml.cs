namespace GymManager.MauiView;

using System.Collections.ObjectModel;
using GymManager.Business.Models;
using GymManager.Business.Services;
using GymManager.Core.Enums;

public partial class TrainersPage : ContentPage
{
	private readonly TrainerService trainerService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly PlanTypeService planTypeService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly ObservableCollection<TrainerListItem> trainerItems = [];
	private readonly List<TrainerListItem> allTrainers = [];

	public TrainersPage()
	{
		InitializeComponent();
		TrainersCollection.ItemsSource = trainerItems;
		LoadSalaryTypes();
		LoadPaymentDays();
		StartDatePicker.Date = DateTime.Today;
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		LoadPlans();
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

	private void LoadPaymentDays()
	{
		var days = new List<PaymentDayItem>
		{
			new(0, "آخر يوم بالشهر")
		};
		for (var d = 1; d <= 31; d++)
		{
			days.Add(new PaymentDayItem(d, $"يوم {d}"));
		}

		PaymentDayPicker.ItemsSource = days;
		PaymentDayPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		PaymentDayPicker.SelectedIndex = 0;
	}

	private void LoadPlans()
	{
		var planTypes = planTypeService.GetAllPlanTypes().Where(p => p.IsActive).ToList();
		PlanTypePicker.ItemsSource = planTypes.Select(p => new PlanTypeItem(p.Id, p.Name)).ToList();
		PlanTypePicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		if (PlanTypePicker.Items.Count > 0)
		{
			PlanTypePicker.SelectedIndex = 0;
		}

		var filterItems = planTypes.Select(p => new PlanTypeItem(p.Id, p.Name)).ToList();
		filterItems.Insert(0, new PlanTypeItem(-1, "الكل"));
		PlanTypeFilterPicker.ItemsSource = filterItems;
		PlanTypeFilterPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		if (PlanTypeFilterPicker.Items.Count > 0)
		{
			PlanTypeFilterPicker.SelectedIndex = 0;
		}
	}

	private void OnPlanFilterChanged(object? sender, EventArgs e)
	{
		ApplyFilters();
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

		var planTypeId = (PlanTypePicker.SelectedItem as PlanTypeItem)!.Id;

		var paymentDay = PaymentDayPicker.SelectedIndex >= 0
			? (PaymentDayPicker.SelectedItem as PaymentDayItem)!.Id
			: 0;

		var request = new AddTrainerRequest(
			Name: NameEntry.Text?.Trim() ?? string.Empty,
			YearsOfExperience: years,
			StartAt: StartDatePicker.Date,
			SalaryType: salaryType,
			SalaryPerMonth: salaryPerMonth,
			SalaryPerMember: salaryPerMember,
			Experiences: string.IsNullOrWhiteSpace(experiences) ? null : experiences,
			Courses: string.IsNullOrWhiteSpace(courses) ? null : courses,
			PlanTypeId: planTypeId,
			PaymentDay: paymentDay);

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

	private void ApplyFilters()
	{
		var selectedPlanTypeId = PlanTypeFilterPicker.SelectedIndex >= 0
			? (PlanTypeFilterPicker.SelectedItem as PlanTypeItem)!.Id
			: -1;
		var search = TrainerSearchBar.Text?.Trim() ?? string.Empty;

		trainerItems.Clear();
		foreach (var item in allTrainers)
		{
			var matchesPlanType = selectedPlanTypeId < 0 || item.PlanTypeId == selectedPlanTypeId;
			var matchesSearch = string.IsNullOrWhiteSpace(search) ||
				item.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
				item.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase);
			if (matchesPlanType && matchesSearch)
			{
				trainerItems.Add(item);
			}
		}
	}

	private void OnTrainerSearchTextChanged(object sender, TextChangedEventArgs e)
	{
		ApplyFilters();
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

	private void ClearForm()
	{
		NameEntry.Text = string.Empty;
		YearsEntry.Text = string.Empty;
		ExperiencesEditor.Text = string.Empty;
		CoursesEditor.Text = string.Empty;
		SalaryPerMonthEntry.Text = string.Empty;
		SalaryPerMemberEntry.Text = string.Empty;
		SalaryTypePicker.SelectedIndex = 0;
		if (PaymentDayPicker.Items.Count > 0)
		{
			PaymentDayPicker.SelectedIndex = 0;
		}
		if (PlanTypePicker.Items.Count > 0)
		{
			PlanTypePicker.SelectedIndex = 0;
		}
		StartDatePicker.Date = DateTime.Today;
	}

	private void RefreshTrainers()
	{
		allTrainers.Clear();
		allTrainers.AddRange(trainerService.GetAllTrainers());
		TrainerSearchBar.Text = string.Empty;
		ApplyFilters();
	}

	private sealed record SalaryTypeItem(int Id, string Name);

	private sealed record PlanTypeItem(int Id, string Name);

	private sealed record PaymentDayItem(int Id, string Name);
}
