// Separates microphone fidelity from native recognizer accuracy without saving audio.
using System.Media;
using System.Reflection;
using System.Speech.Recognition;
using System.Text;

/// <summary>Guides an explicitly requested memory-only recording and optional playback.</summary>
internal static class MicrophoneAccuracyCheck
{
    /// <summary>Reports input, audio fidelity, and recognition of the same microphone sample.</summary>
    public static int Run(RecognizerInfo recognizer, Action<ClipSpeak.MicrophoneCapture> reportDevice, Action<MemoryStream> reportSignal)
    {
        Console.WriteLine("This check records six seconds in memory only. No audio files, clipboard writes, or online services.");
        Console.WriteLine("It will ask separately before playing audio through your default output.");
        Console.WriteLine("Use the microphone you intended for ClipSpeak. Stop other speech/music first.");
        Console.WriteLine("Press Enter to consent and start; type Q then Enter to quit.");
        if (Console.ReadLine() != "") return 0;

        using var capture = new ClipSpeak.MicrophoneCapture();
        reportDevice(capture);
        Console.WriteLine("Recording now. Say: Can you hear me now. Then remain quiet.");
        capture.Start();
        var started = Environment.TickCount64;
        Thread.Sleep(6000);
        using var audio = capture.Stop();
        Console.WriteLine($"Wall duration: {(Environment.TickCount64 - started) / 1000.0:F2}s.");
        reportSignal(audio);

        Console.WriteLine("Type P then Enter to play this sample from memory, or just Enter to skip playback.");
        if (string.Equals(Console.ReadLine(), "P", StringComparison.OrdinalIgnoreCase))
        {
            using var wave = BuildWave(audio.ToArray());
            using var player = new SoundPlayer(wave);
            player.PlaySync();
            Console.WriteLine("Did it sound clear, complete, at normal speed/pitch, and like the intended microphone? Type a short description:");
            Console.WriteLine($"Playback observation: {Console.ReadLine()}");
        }
        else Console.WriteLine("Playback skipped; captured-speech fidelity has not been checked by listening.");

        using var engine = new SpeechRecognitionEngine(recognizer);
        engine.LoadGrammar(new DictationGrammar());
        engine.InitialSilenceTimeout = TimeSpan.Zero;
        engine.BabbleTimeout = TimeSpan.Zero;
        engine.SpeechRecognized += (_, e) => Console.WriteLine($"Phrase confidence (engine score, not probability of correctness): {e.Result.Confidence:F3}");
        engine.SpeechRecognitionRejected += (_, _) => Console.WriteLine("Recognizer rejected a phrase.");
        var recognize = typeof(ClipSpeak.SpeechRecognitionService).GetMethod("RecognizeAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        var text = ((Task<string>)recognize.Invoke(null, new object[] { engine, audio, CancellationToken.None })!).GetAwaiter().GetResult();
        Console.WriteLine($"Production-path transcript: {(text.Length == 0 ? "[no recognized text]" : text)}");
        Console.WriteLine("Share this console output and whether playback sounded correct; no audio upload is needed.");
        return 0;
    }

    /// <summary>Wraps unchanged 16 kHz mono PCM in a memory-only WAV for playback.</summary>
    internal static MemoryStream BuildWave(byte[] pcm)
    {
        var wave = new MemoryStream();
        using (var writer = new BinaryWriter(wave, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + pcm.Length);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write(16000);
            writer.Write(32000);
            writer.Write((ushort)2);
            writer.Write((ushort)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(pcm.Length);
            writer.Write(pcm);
        }
        wave.Position = 0;
        return wave;
    }
}
