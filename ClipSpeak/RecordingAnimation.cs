// Defines decorative recording motion independently of capture and silence detection.
namespace ClipSpeak;

/// <summary>Moves quiet and active recording indicators from right to left.</summary>
internal static class RecordingAnimation
{
    /// <summary>Moves a single quiet-input dot across the indicator once every 1.28 seconds.</summary>
    public static double SilenceDotPosition(int frame) => 43 - 24 * (frame % 32) / 31.0;

    /// <summary>Fades the dot at the edges so its repeating journey has no abrupt jump.</summary>
    public static int SilenceDotBrightness(int frame) => (int)Math.Round(235 * Math.Sin(Math.PI * (frame % 32) / 31.0));

    /// <summary>Moves evenly spaced quiet-input dots quickly from right to left.</summary>
    public static double SilenceDotPosition(int frame, int dot) => 17 + dot * 5 - frame * 1.5 % 5;

    /// <summary>Gives streaming dots equal brightness, fading only as they enter or leave the indicator.</summary>
    public static int SilenceDotBrightness(int frame, int dot)
    {
        var position = SilenceDotPosition(frame, dot);
        return (int)Math.Round(220 * Math.Clamp(Math.Min(position - 17, 45 - position) / 2.5, 0, 1));
    }

    /// <summary>Maps measured microphone volume to the visible bar-height range.</summary>
    public static double VoiceBarHeight(double level) => 2 + 22 * Math.Clamp(level, 0, 1);

    /// <summary>Keeps quiet bars thin while preserving the normal stroke for louder input.</summary>
    public static double VoiceBarWidth(double level) => 1 + 2 * Math.Clamp(level / 0.3, 0, 1);

    /// <summary>Samples a smooth irregular pattern that travels left, without a short repeating cycle.</summary>
    public static double VoiceBarHeight(int frame, int bar)
    {
        // Advancing time samples the pattern from the right; nearby bars share its motion.
        var position = frame / 8.0 + bar;
        var envelope = 0.4 + 0.6 * SmoothNoise(position * 0.19 + 137);
        return 4 + 20 * SmoothNoise(position) * envelope;
    }

    private static double SmoothNoise(double position)
    {
        var index = (uint)Math.Floor(position);
        var fraction = position - Math.Floor(position);
        var blend = fraction * fraction * (3 - 2 * fraction);
        return RandomHeight(index) * (1 - blend) + RandomHeight(index + 1) * blend;
    }

    private static double RandomHeight(uint index)
    {
        // Stable hashed samples give long variation without random changes on each repaint.
        var value = unchecked(index + 0x9E3779B9u);
        value = unchecked((value ^ (value >> 16)) * 0x85EBCA6Bu);
        value = unchecked((value ^ (value >> 13)) * 0xC2B2AE35u);
        return (value ^ (value >> 16)) / (double)uint.MaxValue;
    }
}
