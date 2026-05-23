namespace GymManager.MauiView;

using Microsoft.Extensions.Logging;
using Windows.Media.Capture;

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
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});
//#if WINDOWS
//			.ConfigureMauiHandlers(handlers =>
//			{
//				Microsoft.Maui.Controls.Handlers.ShellHandler.Mapper.AppendToMapping("FlyoutRight", (handler, shell) =>
//				{
//					if (handler.PlatformView is Microsoft.UI.Xaml.FrameworkElement fe)
//					{
//						fe.Loaded += (_, _) =>
//						{
//							SetNavigationViewRTL(fe);
//						};
//					}
//				});

//				static void SetNavigationViewRTL(Microsoft.UI.Xaml.DependencyObject parent)
//				{
//					var name = parent.GetType().Name;
//					if (parent is Microsoft.UI.Xaml.Controls.NavigationView nav)
//					{
//						nav.FlowDirection = Microsoft.UI.Xaml.FlowDirection.RightToLeft;
//						return;
//					}

//					for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
//					{
//						var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
//						SetNavigationViewRTL(child);
//					}
//				}
//			});
//#endif

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
