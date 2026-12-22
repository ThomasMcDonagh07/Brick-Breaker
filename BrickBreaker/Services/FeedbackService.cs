using BrickBreaker.Core.Services;

namespace BrickBreaker.Services;

/// <summary>
/// Vibration feedback. Uses the built-in MAUI HapticFeedback API, so no extra
/// package is needed. Desktop PCs don't vibrate: if the device says it isn't
/// supported we remember that and stop trying, rather than crashing.
/// </summary>
public sealed class FeedbackService
{
    private readonly GameDataService _data;
    private bool _unsupported;
    private long _lastLightTick;

    public FeedbackService(GameDataService data)
    {
        _data = data;
    }

    /// <summary>Small tick, e.g. a brick breaking. Limited so a chain explosion doesn't buzz constantly.</summary>
    public void Light()
    {
        long now = Environment.TickCount64;
        if (now - _lastLightTick < 70) return;
        _lastLightTick = now;
        Perform(HapticFeedbackType.Click);
    }

    /// <summary>Longer buzz, e.g. losing a life.</summary>
    public void Heavy() => Perform(HapticFeedbackType.LongPress);

    private void Perform(HapticFeedbackType type)
    {
        if (_unsupported || !_data.Settings.Haptics) return;
        try
        {
            HapticFeedback.Default.Perform(type);
        }
        catch (FeatureNotSupportedException)
        {
            _unsupported = true;
        }
        catch (Exception ex)
        {
            // e.g. PermissionException if the VIBRATE permission is missing
            System.Diagnostics.Debug.WriteLine($"Haptics failed: {ex.Message}");
            _unsupported = true;
        }
    }
}
