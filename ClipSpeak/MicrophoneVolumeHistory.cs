// Scrolls measured microphone volume through the recording bars.
namespace ClipSpeak;

/// <summary>Keeps recent actual volume samples, with short visual interpolation between updates.</summary>
internal sealed class MicrophoneVolumeHistory
{
    private readonly double[] _levels = new double[5];
    private readonly double[] _previous = new double[5];
    private long _updatedAt;

    /// <summary>Adds the newest measured volume on the right and moves older samples left.</summary>
    public void Add(double level, long milliseconds)
    {
        // Continue from the currently visible heights if another sample arrives early.
        for (var bar = 0; bar < _levels.Length; bar++) _previous[bar] = GetLevel(bar, milliseconds);
        Array.Copy(_levels, 1, _levels, 0, _levels.Length - 1);
        _levels[^1] = double.IsFinite(level) ? Math.Clamp(level, 0, 1) : 0;
        _updatedAt = milliseconds;
    }

    /// <summary>Gets a smoothly interpolated real volume sample for one bar.</summary>
    public double GetLevel(int bar, long milliseconds)
    {
        var blend = Math.Clamp((milliseconds - _updatedAt) / 100.0, 0, 1);
        return _previous[bar] + (_levels[bar] - _previous[bar]) * blend;
    }

    /// <summary>Clears samples so a new recording never displays the previous recording's levels.</summary>
    public void Reset()
    {
        Array.Clear(_levels);
        Array.Clear(_previous);
        _updatedAt = 0;
    }
}
