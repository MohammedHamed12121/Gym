using Microsoft.Extensions.Logging;
using GymManager.Business.Services;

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
}
