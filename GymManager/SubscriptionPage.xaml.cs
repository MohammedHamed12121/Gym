namespace GymManager.MauiView;

using System.Collections.ObjectModel;
using GymManager.Business.Models;
using GymManager.Business.Services;
using GymManager.Core.Enums;

[QueryProperty(nameof(MemberId), "memberId")]
public partial class SubscriptionPage : ContentPage
{
	private readonly SubscriptionService subscriptionService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly MemberDirectoryService memberDirectoryService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly ObservableCollection<SubscriptionListItem> subscriptions = [];

	private int? preselectedMemberId;
	private int? resolvedMemberId;

	public SubscriptionPage()
	{
		InitializeComponent();
		SubscriptionsCollection.ItemsSource = subscriptions;
		SubscriptionStartDatePicker.Date = DateTime.Today;
	}

	public string MemberId
	{
		set
		{
			if (int.TryParse(value, out var parsedId))
			{
				preselectedMemberId = parsedId;
			}
		}
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		LoadFilters();
		LoadSubscriptions();

		if (preselectedMemberId.HasValue)
		{
			MemberIdEntry.Text = preselectedMemberId.Value.ToString();
			preselectedMemberId = null;
		}
	}

	private void LoadFilters()
	{
		LoadPlanTypeFilter();
		LoadTrainerFilter();
		LoadSubscriptionFormPeriod();
		LoadSubscriptionFormPlanType();
		LoadSubscriptionFormTrainers();
	}

	private void OnMemberIdTextChanged(object? sender, TextChangedEventArgs e)
	{
		var text = e.NewTextValue?.Trim() ?? string.Empty;

		if (string.IsNullOrWhiteSpace(text) || !int.TryParse(text, out var memberId) || memberId <= 0)
		{
			MemberNameEntry.Text = string.Empty;
			resolvedMemberId = null;
			return;
		}

		var members = memberDirectoryService.SearchMembers(memberId.ToString());
		var member = members.FirstOrDefault();

		if (member is not null)
		{
			MemberNameEntry.Text = member.Name;
			resolvedMemberId = member.MemberId;
		}
		else
		{
			MemberNameEntry.Text = "لم يتم العثور على العضو";
			resolvedMemberId = null;
		}
	}

	private void LoadPlanTypeFilter()
	{
		var items = new List<FilterItem> { new(-1, "نوع الخطة (الكل)") };
		items.AddRange(subscriptionService.GetAllPlanTypes()
			.Where(pt => pt.IsActive)
			.Select(pt => new FilterItem(pt.Id, pt.Name)));

		FilterPlanTypePicker.ItemsSource = items;
		FilterPlanTypePicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		FilterPlanTypePicker.SelectedIndexChanged += OnFilterChanged;
		FilterPlanTypePicker.SelectedIndex = 0;
	}

	private void LoadTrainerFilter()
	{
		var items = new List<FilterItem> { new(-1, "المدرب (الكل)") };
		items.AddRange(subscriptionService.GetAllTrainers()
			.Where(t => t.IsActive)
			.Select(t => new FilterItem(t.Id, t.Name)));

		FilterTrainerPicker.ItemsSource = items;
		FilterTrainerPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		FilterTrainerPicker.SelectedIndexChanged += OnFilterChanged;
		FilterTrainerPicker.SelectedIndex = 0;
	}

	private void LoadSubscriptionFormPeriod()
	{
		SubscriptionPeriodPicker.ItemsSource = new List<FilterItem>
		{
			new(-1, "المدة (الكل)"),
			new((int)Period.Daily, "يومي"),
			new((int)Period.Monthly, "شهري"),
			new((int)Period.Quarter, "ربع سنوي"),
			new((int)Period.Year, "سنوي")
		};
		SubscriptionPeriodPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		SubscriptionPeriodPicker.SelectedIndexChanged += OnSubscriptionFormChanged;
		SubscriptionPeriodPicker.SelectedIndex = 2;
	}

	private void LoadSubscriptionFormPlanType()
	{
		var items = new List<FilterItem> { new(-1, "اختر نوع الخطة") };
		items.AddRange(subscriptionService.GetAllPlanTypes()
			.Where(pt => pt.IsActive)
			.Select(pt => new FilterItem(pt.Id, pt.Name)));

		SubscriptionPlanTypePicker.ItemsSource = items;
		SubscriptionPlanTypePicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		SubscriptionPlanTypePicker.SelectedIndexChanged += OnSubscriptionFormChanged;
		SubscriptionPlanTypePicker.SelectedIndex = 0;
	}

	private void LoadSubscriptionFormTrainers()
	{
		var selectedPlanType = SubscriptionPlanTypePicker.SelectedIndex > 0
			? SubscriptionPlanTypePicker.SelectedItem as FilterItem
			: null;

		var trainers = selectedPlanType is not null
			? subscriptionService.GetTrainersByPlanTypeId(selectedPlanType.Id)
			: subscriptionService.GetAllTrainers();

		var items = new List<TrainerItem> { new(0, "بدون مدرب") };
		items.AddRange(trainers
			.Where(t => t.IsActive)
			.Select(t => new TrainerItem(t.Id, t.Name)));

		SubscriptionTrainerPicker.ItemsSource = items;
		SubscriptionTrainerPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		SubscriptionTrainerPicker.SelectedIndex = 0;
	}

	private void LoadSubscriptionFormPlans()
	{
		var planTypeId = SubscriptionPlanTypePicker.SelectedIndex > 0
			? (SubscriptionPlanTypePicker.SelectedItem as FilterItem)!.Id
			: -1;

		var periodId = SubscriptionPeriodPicker.SelectedIndex >= 0
			? (SubscriptionPeriodPicker.SelectedItem as FilterItem)!.Id
			: -1;

		var allPlans = subscriptionService.GetAllPlans();
		var filtered = allPlans.Where(p =>
			(planTypeId < 0 || p.PlanTypeName == subscriptionService.GetAllPlanTypes()
				.FirstOrDefault(pt => pt.Id == planTypeId)?.Name) &&
			(periodId < 0 || p.Period == periodId));

		var items = filtered.Select(p => new PlanItem(p.Id, p.Name, p.PriceText)).ToList();
		SubscriptionPlanPicker.ItemsSource = items;
		SubscriptionPlanPicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("DisplayText");
		if (items.Count > 0)
		{
			SubscriptionPlanPicker.SelectedIndex = 0;
		}
	}

	private void OnSubscriptionFormChanged(object? sender, EventArgs e)
	{
		if (sender == SubscriptionPlanTypePicker || sender == SubscriptionPeriodPicker)
		{
			LoadSubscriptionFormPlans();
		}
		if (sender == SubscriptionPlanTypePicker)
		{
			LoadSubscriptionFormTrainers();
		}
	}

	private void OnAddSubscriptionClicked(object sender, EventArgs e)
	{
		SubscriptionMessageLabel.Text = string.Empty;
		SubscriptionMessageLabel.TextColor = Color.FromArgb("#C2410C");

		if (!resolvedMemberId.HasValue)
		{
			SubscriptionMessageLabel.Text = "الرجاء إدخال رقم عضوية صحيح.";
			return;
		}

		var selectedPlan = SubscriptionPlanPicker.SelectedIndex >= 0
			? SubscriptionPlanPicker.SelectedItem as PlanItem
			: null;

		var selectedTrainer = SubscriptionTrainerPicker.SelectedIndex > 0
			? SubscriptionTrainerPicker.SelectedItem as TrainerItem
			: null;

		if (selectedPlan is null)
		{
			SubscriptionMessageLabel.Text = "الرجاء اختيار الخطة.";
			return;
		}

		var request = new AddSubscriptionRequest(
			MemberId: resolvedMemberId.Value,
			PlanId: selectedPlan.Id,
			ActivatedAt: SubscriptionStartDatePicker.Date,
			TrainerId: selectedTrainer?.Id);

		try
		{
			var subscriptionId = subscriptionService.CreateSubscription(request);
			LoadSubscriptions();
			ClearSubscriptionForm();
			SubscriptionMessageLabel.TextColor = Color.FromArgb("#22A06B");
			SubscriptionMessageLabel.Text = $"تمت إضافة الاشتراك برقم {subscriptionId}.";
		}
		catch (Exception ex)
		{
			SubscriptionMessageLabel.Text = $"خطأ: {ex.Message}";
		}
	}

	private async void OnReactivateClicked(object sender, EventArgs e)
	{
		if (sender is not Button button || button.BindingContext is not SubscriptionListItem item)
		{
			return;
		}

		var confirm = await DisplayAlert(
			"تجديد الاشتراك",
			$"هل تريد تجديد اشتراك العضو {item.MemberName} بنفس الخطة ({item.PlanName})؟",
			"نعم",
			"لا");

		if (!confirm)
		{
			return;
		}

		try
		{
			subscriptionService.ReactivateSubscription(item.Id, DateTime.Today);
			LoadSubscriptions();
		}
		catch (Exception ex)
		{
			await DisplayAlert("خطأ", ex.Message, "حسناً");
		}
	}

	private void OnFilterChanged(object? sender, EventArgs e)
	{
		LoadSubscriptions();
	}

	private void OnResetFiltersClicked(object sender, EventArgs e)
	{
		FilterPlanTypePicker.SelectedIndex = 0;
		FilterTrainerPicker.SelectedIndex = 0;
		SubscriptionSearchBar.Text = string.Empty;
	}

	private void OnSearchChanged(object sender, TextChangedEventArgs e)
	{
		LoadSubscriptions();
	}

	private void LoadSubscriptions()
	{
		var planTypeId = FilterPlanTypePicker.SelectedIndex > 0
			? (FilterPlanTypePicker.SelectedItem as FilterItem)!.Id
			: (int?)null;
		var trainerId = FilterTrainerPicker.SelectedIndex > 0
			? (FilterTrainerPicker.SelectedItem as FilterItem)!.Id
			: (int?)null;

		var results = subscriptionService.SearchSubscriptions(
			SubscriptionSearchBar.Text, planTypeId, trainerId, null);

		subscriptions.Clear();
		foreach (var sub in results)
		{
			subscriptions.Add(sub);
		}
	}

	private void ClearSubscriptionForm()
	{
		MemberIdEntry.Text = string.Empty;
		MemberNameEntry.Text = string.Empty;
		resolvedMemberId = null;
		if (SubscriptionPlanTypePicker.Items.Count > 0)
		{
			SubscriptionPlanTypePicker.SelectedIndex = 0;
		}
		if (SubscriptionPeriodPicker.Items.Count > 0)
		{
			SubscriptionPeriodPicker.SelectedIndex = 2;
		}
		if (SubscriptionPlanPicker.Items.Count > 0)
		{
			SubscriptionPlanPicker.SelectedIndex = 0;
		}
		if (SubscriptionTrainerPicker.Items.Count > 0)
		{
			SubscriptionTrainerPicker.SelectedIndex = 0;
		}
		SubscriptionStartDatePicker.Date = DateTime.Today;
	}

	private sealed record FilterItem(int Id, string Name);

	private sealed record PlanItem(int Id, string Name, string PriceText)
	{
		public string DisplayText => $"{Name} - {PriceText} ج.م";
	}

	private sealed record TrainerItem(int Id, string Name);
}
