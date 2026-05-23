namespace GymManager.MauiView;

using System.Collections.ObjectModel;
using GymManager.Business.Models;
using GymManager.Business.Services;

public partial class MainPage : ContentPage
{
	private readonly MemberDirectoryService memberDirectoryService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly ObservableCollection<MemberListItem> filteredMembers = [];

	public MainPage()
	{
		InitializeComponent();

		MembersCollection.ItemsSource = filteredMembers;
		RefreshMembers();
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		RefreshMembers();
	}

	private void OnAddMemberClicked(object sender, EventArgs e)
	{
		FormMessageLabel.Text = string.Empty;
		FormMessageLabel.TextColor = Color.FromArgb("#C2410C");

		decimal? height = decimal.TryParse(HeightEntry.Text?.Trim(), out var h) ? h : null;
		decimal? weight = decimal.TryParse(WeightEntry.Text?.Trim(), out var w) ? w : null;

		var request = new AddMemberRequest(
			FullName: NameEntry.Text?.Trim() ?? string.Empty,
			PhoneNumber: PhoneEntry.Text?.Trim() ?? string.Empty,
			Height: height,
			Weight: weight);

		if (!memberDirectoryService.IsValidAddMemberRequest(request, out var validationMessage))
		{
			FormMessageLabel.Text = validationMessage;
			return;
		}

		var memberId = memberDirectoryService.AddMember(request);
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

	private void RefreshMembers()
	{
		filteredMembers.Clear();

		foreach (var member in memberDirectoryService.SearchMembers(MemberSearchBar.Text))
		{
			filteredMembers.Add(member);
		}

		UpdateDashboard();
	}

	private void UpdateDashboard()
	{
		var summary = memberDirectoryService.GetDashboardSummary();

		ActiveMembersLabel.Text = summary.ActiveSubscriptions.ToString();
		ExpiringMembersLabel.Text = summary.AboutToFinishSubscriptions.ToString();
		CheckInsLabel.Text = summary.TodayCheckIns.ToString();
		PaymentsDueLabel.Text = summary.FinishedSubscriptions.ToString();
	}

	private void ClearForm()
	{
		NameEntry.Text = string.Empty;
		PhoneEntry.Text = string.Empty;
		HeightEntry.Text = string.Empty;
		WeightEntry.Text = string.Empty;
	}
}
