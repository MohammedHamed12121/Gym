using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using GymManager.Business.Services;
using Microsoft.Maui.Handlers;

namespace GymManager.MauiBlazor;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            });

        WindowHandler.Mapper.AppendToMapping("TitleBarFix", (handler, view) =>
        {
#if WINDOWS
            if (handler.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
            {
                var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(nativeWindow);
                var exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, exStyle & ~WS_EX_LAYOUTRTL);
            }
#endif
        });

        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "gym-manager.db");

        builder.Services.AddSingleton(_ => new MemberDirectoryService(dbPath));
        builder.Services.AddSingleton(_ => new SubscriptionService(dbPath));
        builder.Services.AddSingleton(_ => new AttendanceService(dbPath));
        builder.Services.AddSingleton(_ => new PlanService(dbPath));
        builder.Services.AddSingleton(_ => new PlanTypeService(dbPath));
        builder.Services.AddSingleton(_ => new TrainerService(dbPath));
        builder.Services.AddSingleton(_ => new FinanceService(dbPath));

        builder.Services.AddMauiBlazorWebView();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }

#if WINDOWS
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_LAYOUTRTL = 0x00400000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
#endif
}
