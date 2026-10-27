// Measures capture activity for the recording indicator without filtering recorded audio.
namespace ClipSpeak;

/// <summary>Distinguishes quiet input from activity, with hysteresis and a short release hold.</summary>
internal sealed class MicrophoneActivityDetector
{
    private long? _lastActiveAt;

    /// <summary>Gets whether recent input is above the quiet-input threshold.</summary>
    public bool HasActivity { get; private set; }

    /// <summary>Gets RMS microphone volume mapped from -54 to -12 dBFS into a display range of zero to one.</summary>
    public double Level { get; private set; }

    /// <summary>Measures 16-bit mono PCM; all samples remain untouched for transcription.</summary>
    public void Update(ReadOnlySpan<byte> audio, long milliseconds)
    {
        if (audio.Length < 2) return;
        double energy = 0;
        var samples = audio.Length / 2;
        for (var index = 0; index < samples * 2; index += 2)
        {
            var sample = (short)(audio[index] | audio[index + 1] << 8) / 32768.0;
            energy += sample * sample;
        }
        var rms = Math.Sqrt(energy / samples);
        Level = Math.Clamp((20 * Math.Log10(Math.Max(rms, 0.000001)) + 54) / 42, 0, 1);
        // Lower release threshold and 300 ms hold avoid flicker between spoken syllables.
        var threshold = HasActivity ? 0.003 : 0.006;
        if (energy / samples >= threshold * threshold) _lastActiveAt = milliseconds;
        HasActivity = _lastActiveAt is { } last && milliseconds - last < 300;
    }
}
