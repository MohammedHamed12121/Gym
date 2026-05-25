namespace GymManager.MauiView;

using System.Collections.ObjectModel;
using GymManager.Business.Models;
using GymManager.Business.Services;
using GymManager.Core.Enums;

public partial class FinancePage : ContentPage
{
	private readonly FinanceService financeService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));
	private readonly ObservableCollection<FinanceTransactionListItem> transactions = [];

	public FinancePage()
	{
		InitializeComponent();
		TransactionsCollection.ItemsSource = transactions;

		FromDatePicker.Date = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
		ToDatePicker.Date = DateTime.Today;

		LoadFilterTypes();
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		FilterTypePicker.SelectedIndex = 0;
		RefreshData();
	}

	private void LoadFilterTypes()
	{
		var items = new List<FilterOption>
		{
			new(-1, "الكل"),
			new((int)TransactionType.Income, "وارد"),
			new((int)TransactionType.Outgoing, "صادر")
		};
		FilterTypePicker.ItemsSource = items;
		FilterTypePicker.ItemDisplayBinding = new Microsoft.Maui.Controls.Binding("Name");
		FilterTypePicker.SelectedIndex = 0;
		FilterTypePicker.SelectedIndexChanged += OnFilterTypeChanged;
	}

	private void OnFilterClicked(object sender, EventArgs e)
	{
		RefreshData();
	}

	private void OnFilterTypeChanged(object? sender, EventArgs e)
	{
		RefreshTransactions();
	}

	private void RefreshData()
	{
		RefreshSummary();
		RefreshTransactions();
	}

	private void RefreshSummary()
	{
		var fromDate = FromDatePicker.Date;
		var toDate = ToDatePicker.Date;

		if (toDate < fromDate)
		{
			toDate = fromDate;
			ToDatePicker.Date = toDate;
		}

		var summary = financeService.GetSummary(fromDate, toDate);

		TotalIncomeLabel.Text = $"{summary.TotalIncome:F2} ج.م";
		TotalOutgoingLabel.Text = $"{summary.TotalOutgoing:F2} ج.م";
		NetProfitLabel.Text = $"{summary.NetProfit:F2} ج.م";
		NetProfitLabel.TextColor = summary.NetProfit >= 0
			? Color.FromArgb("#22A06B")
			: Color.FromArgb("#C2410C");
	}

	private void RefreshTransactions()
	{
		TransactionType? typeFilter = FilterTypePicker.SelectedIndex switch
		{
			1 => TransactionType.Income,
			2 => TransactionType.Outgoing,
			_ => null
		};

		var results = financeService.SearchTransactions(
			FromDatePicker.Date,
			ToDatePicker.Date,
			typeFilter,
			null);

		transactions.Clear();
		foreach (var t in results)
		{
			transactions.Add(t);
		}
	}

	private sealed record FilterOption(int Id, string Name);
}
