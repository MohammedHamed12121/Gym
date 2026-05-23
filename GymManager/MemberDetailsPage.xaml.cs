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

	private int memberId;

	public MemberDetailsPage()
	{
		InitializeComponent();
		AttendanceHistoryCollection.ItemsSource = attendanceHistory;
		SubscriptionsCollection.ItemsSource = subscriptions;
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
		var details = memberDirectoryService.GetMemberDetails(memberId);
		BindingContext = details;
		DetailsPanel.IsVisible = details is not null;
		NotFoundPanel.IsVisible = details is null;
		AttendancePanel.IsVisible = details is not null;
		SubscriptionsPanel.IsVisible = details is not null;
		AddSubscriptionButton.IsVisible = details is not null;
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
