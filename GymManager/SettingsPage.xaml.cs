namespace GymManager.MauiView;

using GymManager.Business.Services;

public partial class SettingsPage : ContentPage
{
	private readonly MemberDirectoryService memberDirectoryService = new(
		Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db"));

	public SettingsPage()
	{
		InitializeComponent();
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		FormMessageLabel.Text = string.Empty;
	}

	private async void OnClearAllDataClicked(object sender, EventArgs e)
	{
		var confirm = await DisplayAlert("تأكيد", "هل أنت متأكد من حذف جميع البيانات؟ لا يمكن التراجع عن هذا الإجراء.", "نعم، حذف الكل", "إلغاء");
		if (!confirm)
		{
			return;
		}

		memberDirectoryService.ClearAllData();
		FormMessageLabel.Text = "تم حذف جميع البيانات.";
	}
}
