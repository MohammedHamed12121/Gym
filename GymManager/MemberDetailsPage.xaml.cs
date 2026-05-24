namespace GymManager.MauiView;

using System.Collections.ObjectModel;
using GymManager.Business.Models;
using GymManager.Business.Services;
using GymManager.Core.Models;

[QueryProperty(nameof(MemberId), "memberId")]
public partial class MemberDetailsPage : ContentPage
{
	private static readonly string[] ArabicMonths =
		["الكل", "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];

	private readonly MemberDirectoryService memberDirectoryService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly AttendanceService attendanceService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly SubscriptionService subscriptionService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly ObservableCollection<Attendance> attendanceHistory = [];
	private readonly ObservableCollection<SubscriptionListItem> subscriptions = [];
	private readonly ObservableCollection<MemberMeasurementListItem> measurements = [];

	private int memberId;
	private MemberDetails? currentDetails;

	public MemberDetailsPage()
	{
		InitializeComponent();
		AttendanceHistoryCollection.ItemsSource = attendanceHistory;
		SubscriptionsCollection.ItemsSource = subscriptions;
		MeasurementsCollection.ItemsSource = measurements;
	}

	public string MemberId
	{
		set
		{
			if (int.TryParse(value, out var parsedMemberId))
			{
				memberId = parsedMemberId;
				LoadMember();
				LoadSubscriptions();
				InitializeFilters();
				LoadAttendanceHistory();
			}
		}
	}

	private void LoadMember()
	{
		currentDetails = memberDirectoryService.GetMemberDetails(memberId);
		BindingContext = currentDetails;

		var visible = currentDetails is not null;
		DetailsPanel.IsVisible = visible;
		NotFoundPanel.IsVisible = !visible;
		AttendancePanel.IsVisible = visible;
		SubscriptionsPanel.IsVisible = visible;
		MeasurementsPanel.IsVisible = visible;
		AddSubscriptionButton.IsVisible = visible;

		LoadMeasurements();
	}

	private void LoadMeasurements()
	{
		var history = memberDirectoryService.GetMeasurementHistory(memberId);
		var latest = history.FirstOrDefault();

		CurrentHeightLabel.Text = latest?.HeightText ?? "--";
		CurrentWeightLabel.Text = latest?.WeightText ?? "--";
		LastMeasurementDateLabel.Text = latest is not null
			? latest.Date.ToString("dd MMMM yyyy")
			: "--";

		measurements.Clear();
		foreach (var m in history)
		{
			measurements.Add(m);
		}
	}

	private void LoadSubscriptions()
	{
		var today = DateTime.Today;
		var todayAttendance = attendanceService.GetMemberAttendanceFiltered(memberId, today.Year, today.Month, today.Day, 1000);
		var attendedSubscriptionIds = todayAttendance
			.Where(a => a.SubscriptionId.HasValue)
			.Select(a => a.SubscriptionId!.Value)
			.ToHashSet();

		subscriptions.Clear();
		foreach (var sub in subscriptionService.GetMemberSubscriptions(memberId))
		{
			sub.HasAttendedToday = attendedSubscriptionIds.Contains(sub.Id);
			sub.CanCheckIn = sub.Status != "منتهي";
			subscriptions.Add(sub);
		}
	}

	private async void OnAddSubscriptionClicked(object sender, EventArgs e)
	{
		await Shell.Current.GoToAsync($"{nameof(SubscriptionPage)}?memberId={memberId}");
	}

	private void OnEditClicked(object sender, EventArgs e)
	{
		if (currentDetails is null) return;

		EditNameEntry.Text = currentDetails.Name;
		EditPhoneEntry.Text = currentDetails.Phone;

		EditBirthDatePicker.MinimumDate = new DateTime(1900, 1, 1);
		EditBirthDatePicker.MaximumDate = DateTime.Today;

		if (!string.IsNullOrWhiteSpace(currentDetails.DateOfBirthText))
		{
			if (DateTime.TryParse(currentDetails.DateOfBirthText, out var dob))
			{
				EditBirthDatePicker.Date = dob;
			}
			else
			{
				EditBirthDatePicker.Date = DateTime.Today;
			}
		}
		else
		{
			EditBirthDatePicker.Date = DateTime.Today;
		}

		EditMessageLabel.Text = string.Empty;
		DetailsViewPanel.IsVisible = false;
		DetailsEditPanel.IsVisible = true;
	}

	private void OnSaveEditClicked(object sender, EventArgs e)
	{
		var name = EditNameEntry.Text?.Trim() ?? string.Empty;
		var phone = EditPhoneEntry.Text?.Trim() ?? string.Empty;

		if (!memberDirectoryService.IsValidUpdateMemberRequest(name, phone, out var validationMessage))
		{
			EditMessageLabel.Text = validationMessage;
			return;
		}

		DateTime? dateOfBirth = EditBirthDatePicker.Date != EditBirthDatePicker.MinimumDate
			? EditBirthDatePicker.Date
			: null;

		memberDirectoryService.UpdateMember(memberId, name, phone, dateOfBirth);
		LoadMember();
		CancelEdit();
	}

	private void OnCancelEditClicked(object sender, EventArgs e)
	{
		CancelEdit();
	}

	private void CancelEdit()
	{
		DetailsViewPanel.IsVisible = true;
		DetailsEditPanel.IsVisible = false;
	}

	private void OnAddMeasurementClicked(object sender, EventArgs e)
	{
		MeasurementMessageLabel.Text = string.Empty;

		var heightText = HeightEntry.Text?.Trim() ?? string.Empty;
		var weightText = WeightEntry.Text?.Trim() ?? string.Empty;

		if (!decimal.TryParse(heightText, out var height) || height <= 0)
		{
			MeasurementMessageLabel.Text = "الرجاء إدخال طول صحيح.";
			return;
		}

		if (!decimal.TryParse(weightText, out var weight) || weight <= 0)
		{
			MeasurementMessageLabel.Text = "الرجاء إدخال وزن صحيح.";
			return;
		}

		memberDirectoryService.AddMeasurement(memberId, height, weight);
		HeightEntry.Text = string.Empty;
		WeightEntry.Text = string.Empty;
		LoadMember();
	}

	private void InitializeFilters()
	{
		var currentYear = DateTime.Now.Year;

		YearPicker.Items.Clear();
		YearPicker.Items.Add("الكل");
		for (var y = currentYear - 2; y <= currentYear + 1; y++)
		{
			YearPicker.Items.Add(y.ToString());
		}
		YearPicker.SelectedIndex = 0;

		MonthPicker.Items.Clear();
		foreach (var month in ArabicMonths)
		{
			MonthPicker.Items.Add(month);
		}
		MonthPicker.SelectedIndex = 0;

		DayPicker.Items.Clear();
		DayPicker.Items.Add("الكل");
		for (var d = 1; d <= 31; d++)
		{
			DayPicker.Items.Add(d.ToString());
		}
		DayPicker.SelectedIndex = 0;
	}

	private void OnFilterChanged(object sender, EventArgs e)
	{
		LoadAttendanceHistory();
	}

	private void LoadAttendanceHistory()
	{
		var year = GetFilterValue(YearPicker);
		var month = GetFilterValue(MonthPicker);
		var day = GetFilterValue(DayPicker);

		var records = attendanceService.GetMemberAttendanceFiltered(memberId, year, month, day, 20);

		attendanceHistory.Clear();
		foreach (var record in records)
		{
			attendanceHistory.Add(record);
		}
	}

	private void OnClearFiltersClicked(object sender, EventArgs e)
	{
		YearPicker.SelectedIndex = 0;
		MonthPicker.SelectedIndex = 0;
		DayPicker.SelectedIndex = 0;
	}

	private int? GetFilterValue(Picker picker)
	{
		if (picker.SelectedIndex <= 0)
		{
			return null;
		}

		var text = picker.Items[picker.SelectedIndex];

		if (picker == MonthPicker)
		{
			return Array.IndexOf(ArabicMonths, text);
		}

		return int.TryParse(text, out var value) ? value : null;
	}

	private async void OnBackClicked(object sender, EventArgs e)
	{
		await Shell.Current.GoToAsync("..");
	}

	private void OnSubscriptionCheckInClicked(object sender, EventArgs e)
	{
		if (sender is not Button button || button.BindingContext is not SubscriptionListItem sub)
		{
			return;
		}

		attendanceService.CheckIn(memberId, sub.MemberName, sub.Id, sub.PlanName);
		LoadSubscriptions();
	}
}