namespace GymManager.MauiView;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		Routing.RegisterRoute(nameof(MemberDetailsPage), typeof(MemberDetailsPage));
		Routing.RegisterRoute(nameof(SubscriptionPage), typeof(SubscriptionPage));
		Routing.RegisterRoute(nameof(PlanTypePage), typeof(PlanTypePage));
		Routing.RegisterRoute(nameof(PlanPage), typeof(PlanPage));
		Routing.RegisterRoute(nameof(TrainerDetailsPage), typeof(TrainerDetailsPage));
		Routing.RegisterRoute(nameof(PlanDetailPage), typeof(PlanDetailPage));
		Routing.RegisterRoute(nameof(FinancePage), typeof(FinancePage));
	}
}
