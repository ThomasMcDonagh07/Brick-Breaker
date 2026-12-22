using BrickBreaker.Core.Models;

namespace BrickBreaker.Services;

public static class ThemeService
{
    /// <summary>
    /// Setting UserAppTheme makes every AppThemeBinding in the styles switch
    /// to its Light or Dark value. Unspecified = follow the device setting.
    /// </summary>
    public static void Apply(ThemeChoice choice)
    {
        if (Application.Current is null) return;

        Application.Current.UserAppTheme = choice switch
        {
            ThemeChoice.Light => AppTheme.Light,
            ThemeChoice.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
    }

    public static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;
}
