namespace BrickBreaker.Helpers;

/// <summary>
/// Keeps page content readable on wide desktop windows without wasting space on phones:
/// the content is as wide as the window, up to a maximum, and centred.
/// </summary>
public static class Responsive
{
    public static void ConstrainWidth(Page page, View content, double maxWidth, double sideMargin = 16)
    {
        void Apply()
        {
            if (page.Width <= 0) return;
            content.WidthRequest = Math.Min(maxWidth, page.Width - sideMargin * 2);
            content.HorizontalOptions = LayoutOptions.Center;
        }

        page.SizeChanged += (_, _) => Apply();
        Apply();
    }

    public static string FormatTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0) return "–";
        var t = TimeSpan.FromSeconds(seconds);
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m" : $"{t.Minutes}:{t.Seconds:00}";
    }

    public static string Stars(int stars) => new string('★', Math.Clamp(stars, 0, 3)) + new string('☆', 3 - Math.Clamp(stars, 0, 3));
}
