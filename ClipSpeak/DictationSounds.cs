// Plays brief dictation cues outside microphone capture and the UI thread.
namespace ClipSpeak;

internal static class DictationSounds
{
    /// <summary>Plays the start tone on the recording worker before microphone capture begins.</summary>
    public static void PlayStart() => PlayCue(start: true);

    /// <summary>Confirms capture has stopped before final transcription, on the recording worker.</summary>
    public static void PlayStop()
    {
        try
        {
            Console.Beep(800, 70);
        }
        catch { /* Audio feedback must not prevent dictation. */ }
    }

    /// <summary>Plays the ready-to-paste tone on a worker after successful clipboard delivery.</summary>
    public static void PlayTranscriptReady() => PlayCue(start: false);

    private static void PlayCue(bool start)
    {
        try
        {
            // A short blocking tone runs only on the worker, outside microphone capture.
            Console.Beep(start ? 1000 : 650, 100);
            Thread.Sleep(100);
        }
        catch { /* Audio feedback must not prevent dictation. */ }
    }
}
