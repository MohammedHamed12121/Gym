namespace GymManager.MauiView;

using System.Collections.ObjectModel;
using GymManager.Business.Models;
using GymManager.Business.Services;
using GymManager.Core.Enums;

public partial class MainPage : ContentPage
{
	private readonly MemberDirectoryService memberDirectoryService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly AttendanceService attendanceService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly PlanService planService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly PlanTypeService planTypeService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly TrainerService trainerService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly ObservableCollection<MemberListItem> filteredMembers = [];

	public MainPage()
	{
		InitializeComponent();

		MembersCollection.ItemsSource = filteredMembers;
		StartDatePicker.Date = DateTime.Today;

		LoadFilters();
		RefreshPlans();
		RefreshMembers();
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		RefreshPlans();
		RefreshMembers();
	}

	private void LoadFilters()
	{
		MemberPeriodFilterPicker.ItemsSource = new List<FilterItem>
		{
			new(-1, "المدة (الكل)"),
			new((int)Period.Daily, "يومي"),
			new((int)Period.Monthly, "شهري"),
			new((int)Period.Quarter, "ربع سنوي"),
			new((int)Period.Year, "سنوي")
		};
		MemberPeriodFilterPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		MemberPeriodFilterPicker.SelectedIndexChanged += OnMemberFilterChanged;
		MemberPeriodFilterPicker.SelectedIndex = 2;

		MemberPlanTypeFilterPicker.ItemsSource = new List<FilterItem>
		{
			new(-1, "النوع (الكل)")
		};
		MemberPlanTypeFilterPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		MemberPlanTypeFilterPicker.SelectedIndexChanged += OnMemberFilterChanged;
		LoadPlanTypeFilters();
	}

	private void LoadPlanTypeFilters()
	{
		var items = planTypeService.GetAllPlanTypes()
			.Where(pt => pt.IsActive)
			.Select(pt => new FilterItem(pt.Id, pt.Name))
			.ToList();
		MemberPlanTypeFilterPicker.ItemsSource = items;
		if (items.Count > 0)
		{
			MemberPlanTypeFilterPicker.SelectedIndex = 0;
		}
	}

	private void OnMemberFilterChanged(object? sender, EventArgs e)
	{
		RefreshPlans();
		RefreshTrainerPicker();
	}

	private void RefreshPlans()
	{
		var periodId = MemberPeriodFilterPicker.SelectedIndex >= 0
			? (MemberPeriodFilterPicker.SelectedItem as FilterItem)!.Id
			: -1;
		var planTypeId = MemberPlanTypeFilterPicker.SelectedIndex >= 0
			? (MemberPlanTypeFilterPicker.SelectedItem as FilterItem)!.Id
			: -1;

		var allPlans = planService.GetAllPlans();
		var filtered = allPlans.Where(p =>
			(periodId < 0 || p.Period == periodId) &&
			(planTypeId < 0 || p.PlanTypeName == planTypeService.GetAllPlanTypes()
				.FirstOrDefault(pt => pt.Id == planTypeId)?.Name));

		PlanPicker.ItemsSource = filtered.Select(p => new PlanItem(p.Id, p.Name, p.PriceText)).ToList();
		PlanPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("DisplayText");
		if (PlanPicker.Items.Count > 0)
		{
			PlanPicker.SelectedIndex = 0;
		}

		RefreshTrainerPicker();
	}

	private void RefreshTrainerPicker()
	{
		var planTypeId = MemberPlanTypeFilterPicker.SelectedIndex >= 0
			? (MemberPlanTypeFilterPicker.SelectedItem as FilterItem)!.Id
			: -1;

		var trainers = planTypeId > 0
			? trainerService.GetTrainersByPlanTypeId(planTypeId)
			: trainerService.GetAllTrainers();

		var items = new List<TrainerItem> { new(0, "بدون مدرب") };
		items.AddRange(trainers
			.Where(t => t.IsActive)
			.Select(t => new TrainerItem(t.Id, t.Name)));

		MemberTrainerPicker.ItemsSource = items;
		MemberTrainerPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		MemberTrainerPicker.SelectedIndex = 0;
	}

	private void OnAddMemberClicked(object sender, EventArgs e)
	{
		FormMessageLabel.Text = string.Empty;
		FormMessageLabel.TextColor = Color.FromArgb("#C2410C");

		var selectedPlan = PlanPicker.SelectedIndex >= 0
			? PlanPicker.SelectedItem as PlanItem
			: null;

		var selectedTrainer = MemberTrainerPicker.SelectedIndex > 0
			? MemberTrainerPicker.SelectedItem as TrainerItem
			: null;

		var request = new AddMemberRequest(
			FullName: NameEntry.Text?.Trim() ?? string.Empty,
			PhoneNumber: PhoneEntry.Text?.Trim() ?? string.Empty,
			PlanId: selectedPlan?.Id ?? 0,
			PlanName: selectedPlan?.Name ?? string.Empty,
			StartDate: StartDatePicker.Date,
			TrainerId: selectedTrainer?.Id);

		if (!memberDirectoryService.IsValidAddMemberRequest(request, out var validationMessage))
		{
			FormMessageLabel.Text = validationMessage;
			return;
		}

		var memberId = memberDirectoryService.AddMember(request);
		attendanceService.CheckIn(memberId, request.FullName, request.PlanName);
		RefreshMembers();
		ClearForm();

		FormMessageLabel.TextColor = Color.FromArgb("#22A06B");
		FormMessageLabel.Text = $"تمت إضافة العضو برقم عضوية {memberId}.";
	}

	private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
	{
		RefreshMembers();
	}

	private async void OnMemberSelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (e.CurrentSelection.FirstOrDefault() is not MemberListItem member)
		{
			return;
		}

		((CollectionView)sender).SelectedItem = null;
		await Shell.Current.GoToAsync($"{nameof(MemberDetailsPage)}?memberId={member.MemberId}");
	}

	private void OnCheckInClicked(object sender, EventArgs e)
	{
		if (sender is not Button button || button.BindingContext is not MemberListItem member)
		{
			return;
		}

		attendanceService.CheckIn(member.MemberId, member.Name, member.Plan);
		RefreshMembers();
	}

	private void RefreshMembers()
	{
		var todayAttendees = attendanceService.GetTodayAttendance()
			.Select(a => a.MemberId)
			.ToHashSet();

		filteredMembers.Clear();

		foreach (var member in memberDirectoryService.SearchMembers(MemberSearchBar.Text))
		{
			member.IsCheckedIn = todayAttendees.Contains(member.MemberId);
			filteredMembers.Add(member);
		}

		UpdateDashboard();
	}

	private void UpdateDashboard()
	{
		var summary = memberDirectoryService.GetDashboardSummary();

		ActiveMembersLabel.Text = summary.ActiveMembers.ToString();
		ExpiringMembersLabel.Text = summary.ExpiringMembers.ToString();
		CheckInsLabel.Text = attendanceService.GetTodayCheckInCount().ToString();
		PaymentsDueLabel.Text = summary.ExpiredSubscriptions.ToString();
	}

	private void ClearForm()
	{
		NameEntry.Text = string.Empty;
		PhoneEntry.Text = string.Empty;
		if (PlanPicker.Items.Count > 0)
		{
			PlanPicker.SelectedIndex = 0;
		}
		if (MemberTrainerPicker.Items.Count > 0)
		{
			MemberTrainerPicker.SelectedIndex = 0;
		}
		StartDatePicker.Date = DateTime.Today;
	}

	private sealed record FilterItem(int Id, string Name);

	private sealed record PlanItem(int Id, string Name, string PriceText)
	{
		public string DisplayText => $"{Name} - {PriceText} ج.م";
	}

	private sealed record TrainerItem(int Id, string Name);
}
