using BrickBreaker.Core.Services;
using BrickBreaker.Helpers;
using BrickBreaker.Services;

namespace BrickBreaker;

public partial class App : Application
{
    private readonly GameDataService _data;

    public App(GameDataService data)
    {
        InitializeComponent();
        _data = data;
        // Whenever a setting changes, re-apply the app-wide ones (theme, animations).
        _data.SettingsChanged += (_, _) => ApplyGlobalSettings();
    }

    // Application.MainPage is obsolete - CreateWindow is the current way to set the first page.
    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell())
        {
            Title = "Brick Breaker",
            // Only used on Windows: a sensible portrait-ish starting size for a Breakout game.
            Width = 560,
            Height = 860,
            MinimumWidth = 360,
            MinimumHeight = 520
        };
    }

    protected override async void OnStart()
    {
        base.OnStart();
        try
        {
            await _data.EnsureLoadedAsync();
            ApplyGlobalSettings();
        }
        catch (Exception ex)
        {
            // Loading already handles missing/damaged files; this is a last safety net.
            System.Diagnostics.Debug.WriteLine($"Startup load failed: {ex}");
        }
    }

    private void ApplyGlobalSettings()
    {
        ThemeService.Apply(_data.Settings.Theme);
        Anim.Reduced = _data.Settings.ReducedMotion;
    }
}
