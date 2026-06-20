using System.Globalization;

namespace GymManager.MauiBlazor;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();

        var culture = new CultureInfo("ar-EG");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        MainPage = new MainPage();
    }
}
