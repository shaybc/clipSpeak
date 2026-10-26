// Finds non-overlapping speech chunk boundaries in 16 kHz mono PCM.
namespace ClipSpeak;

/// <summary>Uses pauses for chunk completion, with bounded windows for uninterrupted speech.</summary>
internal static class AudioChunkPlanner
{
    private const int FrameBytes = 640; // 20 ms at 16 kHz / 16-bit.
    private const int MaximumBytes = 12 * 32000;

    /// <summary>Returns a completed chunk length, or zero while additional speech is needed.</summary>
    public static int FindBoundary(ReadOnlySpan<byte> audio, bool completed)
    {
        if (audio.Length == 0) return 0;
        var speaking = false;
        var quietFrames = 0;
        var quietest = double.MaxValue;
        var quietBoundary = MaximumBytes;
        var scanLength = Math.Min(audio.Length, MaximumBytes);
        for (var offset = 0; offset + FrameBytes <= scanLength; offset += FrameBytes)
        {
            double energy = 0;
            for (var index = offset; index < offset + FrameBytes; index += 2)
            {
                var sample = (short)(audio[index] | audio[index + 1] << 8) / 32768.0;
                energy += sample * sample;
            }
            energy /= FrameBytes / 2;
            if (energy > 0.000004) { speaking = true; quietFrames = 0; }
            else quietFrames++;
            // Pause detection only chooses a boundary; it never drops quiet audio.
            if (speaking && quietFrames >= 20 && offset + FrameBytes >= 2 * 32000)
                return offset + FrameBytes;
            if (offset >= 10 * 32000 && energy < quietest)
            {
                quietest = energy;
                quietBoundary = offset + FrameBytes;
            }
        }
        if (audio.Length >= MaximumBytes) return quietBoundary;
        return completed ? audio.Length - audio.Length % 2 : 0;
    }
}
