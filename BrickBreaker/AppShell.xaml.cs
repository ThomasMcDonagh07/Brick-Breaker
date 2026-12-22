using BrickBreaker.Views;

namespace BrickBreaker;

public partial class AppShell : Shell
{
    // Route names are kept as constants so a typo is a compile error, not a runtime crash.
    public const string GameRoute = "game";
    public const string LevelsRoute = "levels";
    public const string SettingsRoute = "settings";
    public const string StatsRoute = "stats";

    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute(GameRoute, typeof(GamePage));
        Routing.RegisterRoute(LevelsRoute, typeof(LevelSelectPage));
        Routing.RegisterRoute(SettingsRoute, typeof(SettingsPage));
        Routing.RegisterRoute(StatsRoute, typeof(StatsPage));
    }
}
