// Owns offline dictation sessions independently of text-to-speech.
using System.Globalization;
using System.Speech.AudioFormat;
using System.Speech.Recognition;

namespace ClipSpeak;

/// <summary>Captures a bounded session and recognizes its audio locally after stopping.</summary>
internal sealed class SpeechRecognitionService : IDisposable
{
    private readonly CancellationTokenSource _shutdown = new();
    private TaskCompletionSource? _stop;
    private CancellationTokenSource? _sessionCancellation;
    private bool _disposed;
    private volatile bool _saveDiagnosticAudio;
    private volatile DictationRecognitionSession? _recognitionSession;

    /// <summary>Signals UI state changes; callbacks are raised on the calling UI thread.</summary>
    public event Action<string>? StateChanged;

    /// <summary>Publishes committed text and a revisable draft on the UI thread.</summary>
    public event Action<DictationTranscriptUpdate>? TranscriptUpdated;

    /// <summary>Reports microphone activity changes on the UI thread during capture.</summary>
    public event Action<bool>? ActivityChanged;

    /// <summary>Reports measured microphone volume on the UI thread while capture continues.</summary>
    public event Action<double>? LevelChanged;

    /// <summary>Enables incremental recognition for the next session.</summary>
    public bool Streaming { get; set; }

    /// <summary>Receives each finalized chunk on the UI thread, before the session completes.</summary>
    public Func<string, Task>? FinalizedChunkHandler { get; set; }

    private int _sessionId;

    /// <summary>Gets whether a session is preparing, listening, or finishing.</summary>
    public bool IsActive => _stop is not null;

    /// <summary>Selects the initial local engine; the pill can change unfinalized audio while listening.</summary>
    public SpeechRecognitionBackend Backend { get; set; } = SpeechRecognitionBackend.WhisperCpp;

    /// <summary>Selects the initial spoken language; the pill can change it while listening.</summary>
    public DictationLanguage Language { get; set; } = DictationLanguage.English;

    /// <summary>Gets this session's diagnostic save outcome, or null when saving was disabled.</summary>
    public string? DiagnosticAudioNotice { get; private set; }

    /// <summary>Controls retention at recording stop, including settings changed during capture.</summary>
    public bool SaveDiagnosticAudio
    {
        get => _saveDiagnosticAudio;
        set => _saveDiagnosticAudio = value;
    }

    /// <summary>Controls the start cue for the next recording.</summary>
    public bool PlayStartSound { get; set; } = true;

    /// <summary>Requests the active recording to stop; repeated requests are harmless.</summary>
    public void Stop() => _stop?.TrySetResult();

    /// <summary>Discards active capture and cancels any remaining transcription.</summary>
    public void Cancel() => _sessionCancellation?.Cancel();

    /// <summary>Changes the language of unfinalized audio while capture is still running.</summary>
    public bool TryChangeLanguage(DictationLanguage language, SpeechRecognitionBackend backend)
    {
        var session = _recognitionSession;
        if (_disposed || !Enum.IsDefined(language) || !Enum.IsDefined(backend) || _stop is null || _stop.Task.IsCompleted || session is null) return false;
        session.ChangeLanguage(language, backend);
        return true;
    }

    /// <summary>Runs one offline session, returning only finalized text; errors preserve the clipboard.</summary>
    public async Task<string> ListenAsync()
    {
        if (_disposed || IsActive) throw new InvalidOperationException("Dictation is already active or unavailable.");
        DiagnosticAudioNotice = null;
        var backend = Backend;
        var language = Language;
        var streaming = Streaming;
        var playStartSound = PlayStartSound;
        var chunkHandler = FinalizedChunkHandler;
        var sessionId = Interlocked.Increment(ref _sessionId);
        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var sessionCancellation = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
        _sessionCancellation = sessionCancellation;
        _stop = stop;
        StateChanged?.Invoke("Starting dictation");
        try
        {
            return await Task.Run(async () =>
            {
                var token = sessionCancellation.Token;
                if (!Enum.IsDefined(language)) throw new InvalidOperationException("Choose a valid dictation language in Configure.");
                using var recognition = new DictationRecognitionSession(language, backend, OpenWindowsRecognizer, RecognizeAsync);
                _recognitionSession = recognition;
                using var capture = new MicrophoneCapture();
                token.ThrowIfCancellationRequested();
                if (playStartSound) DictationSounds.PlayStart();
                capture.Start();
                using var liveCancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
                var live = streaming ? new StreamingTranscriptionSession() : null;
                Task<string> RecognizeChunk(MemoryStream chunk, CancellationToken cancellation) =>
                    recognition.RecognizeAsync(chunk, cancellation);
                var liveTask = live is null ? null : Task.Run(() => live.RunAsync(capture.Snapshot, RecognizeChunk,
                    update => PostPreview(update, sessionId),
                    chunk => chunkHandler is null ? Task.CompletedTask : DeliverChunkAsync(chunkHandler, chunk, sessionId, liveCancellation.Token),
                    liveCancellation.Token));
                try
                {
                    var started = Environment.TickCount64;
                    PostState($"Listening ({recognition.Description})");
                    bool? previousActivity = null;
                    while (!stop.Task.IsCompleted)
                    {
                        await Task.WhenAny(stop.Task, Task.Delay(100, token));
                        token.ThrowIfCancellationRequested();
                        if (liveTask?.IsFaulted == true) await liveTask;
                        if (Environment.TickCount64 - started >= 600000)
                            throw new InvalidOperationException("Dictation reached the ten-minute limit. Start a shorter recording.");
                        if (capture.Error is { } error) throw new InvalidOperationException(error);
                        var activity = capture.HasActivity;
                        var activityChanged = activity != previousActivity;
                        previousActivity = activity;
                        var level = capture.Level;
                        _context?.Post(_ =>
                        {
                            if (_disposed || sessionId != _sessionId) return;
                            if (activityChanged) ActivityChanged?.Invoke(activity);
                            LevelChanged?.Invoke(level);
                        }, null);
                    }
                    using var audio = capture.Stop();
                    token.ThrowIfCancellationRequested();
                    PostState("Finishing dictation");
                    DictationSounds.PlayStop();
                    token.ThrowIfCancellationRequested();
                    if (audio.Length == 0) return "";
                    if (SaveDiagnosticAudio)
                    {
                        DiagnosticAudioNotice = DictationAudioDiagnostics.TrySave(audio, DictationAudioDiagnostics.RecordingPath, out var saveError)
                            ? $"Diagnostic audio saved: {DictationAudioDiagnostics.RecordingPath}"
                            : saveError;
                    }
                    if (live is not null)
                    {
                        live.Complete(audio.ToArray());
                        return await liveTask!.WaitAsync(recognition.CompletionTimeout, token);
                    }
                    return await RecognizeChunk(audio, token);
                }
                finally
                {
                    liveCancellation.Cancel();
                    if (liveTask is not null)
                    {
                        try { await liveTask; } catch { /* The primary operation reports recognition/cancellation errors. */ }
                    }
                }
            });
        }
        finally
        {
            _sessionCancellation = null;
            _recognitionSession = null;
            _stop = null;
        }
    }

    private SynchronizationContext? _context;

    private void PostPreview(DictationTranscriptUpdate update, int sessionId)
    {
        _context?.Post(_ =>
        {
            if (!_disposed && _sessionCancellation?.IsCancellationRequested == false && sessionId == _sessionId) TranscriptUpdated?.Invoke(update);
        }, null);
    }

    private Task DeliverChunkAsync(Func<string, Task> handler, string text, int sessionId, CancellationToken token)
    {
        if (_context is null) throw new InvalidOperationException("Initialize the UI context before streaming into an application.");
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _context.Post(async _ =>
        {
            try
            {
                token.ThrowIfCancellationRequested();
                if (_disposed || sessionId != _sessionId) throw new OperationCanceledException(token);
                await handler(text);
                completed.TrySetResult();
            }
            catch (OperationCanceledException) { completed.TrySetCanceled(); }
            catch (Exception error) { completed.TrySetException(error); }
        }, null);
        return completed.Task.WaitAsync(token);
    }

    private static SpeechRecognitionEngine OpenWindowsRecognizer(DictationLanguage language)
    {
        var languageCode = language == DictationLanguage.Hebrew ? "he" : "en";
        var languageName = language == DictationLanguage.Hebrew ? "Hebrew" : "English";
        var english = SpeechRecognitionEngine.InstalledRecognizers()
            .Where(info => info.Culture.TwoLetterISOLanguageName == languageCode)
            .OrderByDescending(info => info.Culture.Name == CultureInfo.CurrentUICulture.Name)
            .ThenByDescending(info => info.Culture.Name == "en-US")
            .ThenBy(info => info.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        if (english is null) throw new InvalidOperationException($"Install a {languageName} Windows desktop speech recognizer before using Windows dictation, or choose a bundled model in Configure. Text-to-speech voices alone are insufficient.");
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
        var sessionId = _sessionId;
        _context?.Post(_ =>
        {
            if (!_disposed && sessionId == _sessionId && _sessionCancellation?.IsCancellationRequested == false)
                StateChanged?.Invoke(state);
        }, null);
    }

    private static async Task<string> RecognizeAsync(SpeechRecognitionEngine engine, Stream audio, CancellationToken token)
    {
        var phrases = new List<string>();
        var completed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<SpeechRecognizedEventArgs> recognized = (_, e) =>
        {
            lock (phrases)
            {
                if (!string.IsNullOrWhiteSpace(e.Result.Text)) phrases.Add(e.Result.Text.Trim());
            }
        };
        EventHandler<RecognizeCompletedEventArgs> finished = (_, e) =>
        {
            if (e.Error is not null) completed.TrySetException(e.Error);
            else if (e.Cancelled) completed.TrySetCanceled();
            else
            {
                lock (phrases) completed.TrySetResult(string.Join(" ", phrases));
            }
        };
        engine.SpeechRecognized += recognized;
        engine.RecognizeCompleted += finished;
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
            engine.SpeechRecognized -= recognized;
            engine.RecognizeCompleted -= finished;
            engine.SetInputToNull();
        }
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
