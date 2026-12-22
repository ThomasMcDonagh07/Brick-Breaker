using BrickBreaker.Core.Services;
using BrickBreaker.Services;
using BrickBreaker.ViewModels;
using BrickBreaker.Views;
using Microsoft.Extensions.Logging;

namespace BrickBreaker;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        // Services - one shared instance for the whole app (singleton)
        // JsonStorage writes into the MAUI app data folder, as the brief requires.
        builder.Services.AddSingleton(_ => new JsonStorage(FileSystem.AppDataDirectory));
        builder.Services.AddSingleton<GameDataService>();
        builder.Services.AddSingleton<FeedbackService>();
        builder.Services.AddSingleton<PaddleImageService>();

        // View models and pages - a new one each time the page is opened (transient)
        builder.Services.AddTransient<MenuViewModel>();
        builder.Services.AddTransient<LevelSelectViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();
        builder.Services.AddTransient<StatsViewModel>();

        builder.Services.AddTransient<MenuPage>();
        builder.Services.AddTransient<GamePage>();
        builder.Services.AddTransient<LevelSelectPage>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<StatsPage>();

        return builder.Build();
    }
}
