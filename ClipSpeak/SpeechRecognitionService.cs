// Owns offline English dictation sessions independently of text-to-speech.
using System.Globalization;
using System.Speech.AudioFormat;
using System.Speech.Recognition;

namespace ClipSpeak;

/// <summary>Captures a bounded session and recognizes its audio locally after stopping.</summary>
internal sealed class SpeechRecognitionService : IDisposable
{
    private readonly CancellationTokenSource _shutdown = new();
    private TaskCompletionSource? _stop;
    private bool _disposed;
    private volatile bool _saveDiagnosticAudio;

    /// <summary>Signals UI state changes; callbacks are raised on the calling UI thread.</summary>
    public event Action<string>? StateChanged;

    /// <summary>Gets whether a session is preparing, listening, or finishing.</summary>
    public bool IsActive => _stop is not null;

    /// <summary>Selects the local engine for the next recording; active sessions keep their engine.</summary>
    public SpeechRecognitionBackend Backend { get; set; } = SpeechRecognitionBackend.WhisperCpp;

    /// <summary>Gets this session's diagnostic save outcome, or null when saving was disabled.</summary>
    public string? DiagnosticAudioNotice { get; private set; }

    /// <summary>Controls retention at recording stop, including settings changed during capture.</summary>
    public bool SaveDiagnosticAudio
    {
        get => _saveDiagnosticAudio;
        set => _saveDiagnosticAudio = value;
    }

    /// <summary>Requests the active recording to stop; repeated requests are harmless.</summary>
    public void Stop() => _stop?.TrySetResult();

    /// <summary>Runs one offline session, returning only finalized text; errors preserve the clipboard.</summary>
    public async Task<string> ListenAsync()
    {
        if (_disposed || IsActive) throw new InvalidOperationException("Dictation is already active or unavailable.");
        DiagnosticAudioNotice = null;
        var backend = Backend;
        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _stop = stop;
        StateChanged?.Invoke("Starting dictation");
        try
        {
            return await Task.Run(async () =>
            {
                var token = _shutdown.Token;
                using var engine = backend == SpeechRecognitionBackend.Windows ? OpenWindowsRecognizer() : null;
                using var whisper = backend == SpeechRecognitionBackend.WhisperCpp ? new WhisperSpeechRecognizer() : null;
                if (engine is null && whisper is null) throw new InvalidOperationException("Choose a valid dictation engine in Configure.");
                using var capture = new MicrophoneCapture();
                token.ThrowIfCancellationRequested();
                PlayCue(start: true);
                capture.Start();
                var started = Environment.TickCount64;
                PostState($"Listening ({engine?.RecognizerInfo.Culture.Name ?? "Whisper English"})");
                while (!stop.Task.IsCompleted)
                {
                    await Task.WhenAny(stop.Task, Task.Delay(100, token));
                    token.ThrowIfCancellationRequested();
                    if (Environment.TickCount64 - started >= 600000)
                        throw new InvalidOperationException("Dictation reached the ten-minute limit. Start a shorter recording.");
                    if (capture.Error is { } error) throw new InvalidOperationException(error);
                }
                using var audio = capture.Stop();
                token.ThrowIfCancellationRequested();
                PlayCue(start: false);
                PostState("Finishing dictation");
                token.ThrowIfCancellationRequested();
                if (audio.Length == 0) return "";
                if (SaveDiagnosticAudio)
                {
                    DiagnosticAudioNotice = DictationAudioDiagnostics.TrySave(audio, DictationAudioDiagnostics.RecordingPath, out var saveError)
                        ? $"Diagnostic audio saved: {DictationAudioDiagnostics.RecordingPath}"
                        : saveError;
                }
                return whisper is not null ? whisper.Recognize(audio, token) : await RecognizeAsync(engine!, audio, token);
            });
        }
        finally
        {
            _stop = null;
        }
    }

    private SynchronizationContext? _context;

    private static SpeechRecognitionEngine OpenWindowsRecognizer()
    {
        var english = SpeechRecognitionEngine.InstalledRecognizers()
            .Where(info => info.Culture.TwoLetterISOLanguageName == "en")
            .OrderByDescending(info => info.Culture.Name == CultureInfo.CurrentUICulture.Name)
            .ThenByDescending(info => info.Culture.Name == "en-US")
            .ThenBy(info => info.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        if (english is null) throw new InvalidOperationException("Install an English Windows desktop speech recognizer before using offline dictation. Text-to-speech voices alone are insufficient.");
        var engine = new SpeechRecognitionEngine(english);
        try
        {
            engine.LoadGrammar(new DictationGrammar());
            engine.InitialSilenceTimeout = TimeSpan.Zero;
            engine.BabbleTimeout = TimeSpan.Zero;
            return engine;
        }
        catch { engine.Dispose(); throw; }
    }

    /// <summary>Captures the WinForms synchronization context for session status updates.</summary>
    public void Initialize() => _context = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

    private void PostState(string state)
    {
        _context?.Post(_ => { if (!_disposed) StateChanged?.Invoke(state); }, null);
    }

    private static async Task<string> RecognizeAsync(SpeechRecognitionEngine engine, Stream audio, CancellationToken token)
    {
        var phrases = new List<string>();
        var completed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.SpeechRecognized += (_, e) =>
        {
            lock (phrases)
            {
                if (!string.IsNullOrWhiteSpace(e.Result.Text)) phrases.Add(e.Result.Text.Trim());
            }
        };
        engine.RecognizeCompleted += (_, e) =>
        {
            if (e.Error is not null) completed.TrySetException(e.Error);
            else if (e.Cancelled) completed.TrySetCanceled();
            else
            {
                lock (phrases) completed.TrySetResult(string.Join(" ", phrases));
            }
        };
        engine.SetInputToAudioStream(audio, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
        engine.RecognizeAsync(RecognizeMode.Multiple);
        try
        {
            return await completed.Task.WaitAsync(TimeSpan.FromSeconds(60), token);
        }
        catch
        {
            engine.RecognizeAsyncCancel();
            // Let pending callbacks finish before disposing their engine and input stream.
            try { await completed.Task.WaitAsync(TimeSpan.FromSeconds(2)); } catch { }
            throw;
        }
        finally
        {
            engine.SetInputToNull();
        }
    }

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

    /// <summary>Cancels active work; session-owned resources are released by its finally blocks.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _shutdown.Cancel();
        _stop?.TrySetResult();
    }
}
