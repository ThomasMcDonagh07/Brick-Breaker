namespace BrickBreaker.Helpers;

/// <summary>
/// Small reusable animations. They all check the Reduced Motion setting first,
/// so that setting affects every page from one place.
///
/// Note: in .NET 10 FadeTo/ScaleTo/TranslateTo are obsolete; the *Async versions are used.
/// </summary>
public static class Anim
{
    /// <summary>Set from the Reduced Motion setting in App.xaml.cs.</summary>
    public static bool Reduced { get; set; }

    /// <summary>Fade and grow a view into place (used for overlays and cards).</summary>
    public static async Task PopInAsync(VisualElement view, uint length = 260)
    {
        if (Reduced)
        {
            view.Opacity = 1;
            view.Scale = 1;
            return;
        }
        view.Opacity = 0;
        view.Scale = 0.85;
        await Task.WhenAll(
            view.FadeToAsync(1, length, Easing.CubicOut),
            view.ScaleToAsync(1, length, Easing.SpringOut));
    }

    /// <summary>Quick grow-and-shrink, e.g. the lives counter when a life is lost.</summary>
    public static async Task PulseAsync(VisualElement view, double scale = 1.35)
    {
        if (Reduced) return;
        await view.ScaleToAsync(scale, 110, Easing.CubicOut);
        await view.ScaleToAsync(1, 160, Easing.CubicIn);
    }

    /// <summary>Side-to-side shake, used to say "no" (e.g. tapping a locked level).</summary>
    public static async Task ShakeAsync(VisualElement view)
    {
        if (Reduced) return;
        foreach (double x in new double[] { -10, 10, -6, 6, 0 })
            await view.TranslateToAsync(x, 0, 45);
    }

    /// <summary>Text that floats up and fades, e.g. "+1 LIFE".</summary>
    public static async Task FloatTextAsync(Label label, string text)
    {
        label.Text = text;
        label.TranslationY = 0;
        label.Opacity = 1;
        if (Reduced)
        {
            await Task.Delay(900);
            label.Opacity = 0;
            return;
        }
        label.Scale = 0.7;
        await label.ScaleToAsync(1.1, 140, Easing.CubicOut);
        await Task.WhenAll(
            label.TranslateToAsync(0, -50, 700, Easing.CubicOut),
            label.FadeToAsync(0, 700, Easing.CubicIn));
    }

    /// <summary>Bricks dropping into place one after another (menu title decoration).</summary>
    public static async Task DropInAsync(IEnumerable<VisualElement> views)
    {
        var list = views.ToList();
        if (Reduced)
        {
            foreach (var v in list) { v.Opacity = 1; v.TranslationY = 0; }
            return;
        }
        foreach (var v in list) { v.Opacity = 0; v.TranslationY = -40; }

        var tasks = new List<Task>();
        for (int i = 0; i < list.Count; i++)
        {
            var v = list[i];
            tasks.Add(DelayThen(i * 70, () => Task.WhenAll(
                v.FadeToAsync(1, 200),
                v.TranslateToAsync(0, 0, 450, Easing.BounceOut))));
        }
        await Task.WhenAll(tasks);
    }

    private static async Task DelayThen(int ms, Func<Task> action)
    {
        await Task.Delay(ms);
        await action();
    }
}
