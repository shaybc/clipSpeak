// Serializes engine changes and recognizes unfinalized audio in the selected language.
using System.Speech.Recognition;

namespace ClipSpeak;

/// <summary>Owns recording-time engine selection; only its recognition worker loads or disposes engines.</summary>
internal sealed class DictationRecognitionSession : IDisposable
{
    private readonly object _selectionLock = new();
    private readonly Func<DictationLanguage, SpeechRecognitionEngine> _openWindows;
    private readonly Func<SpeechRecognitionEngine, Stream, CancellationToken, Task<string>> _recognizeWindows;
    private (DictationLanguage Language, SpeechRecognitionBackend Backend) _requested;
    private (DictationLanguage Language, SpeechRecognitionBackend Backend) _loaded;
    private SpeechRecognitionEngine? _windows;
    private WhisperSpeechRecognizer? _whisper;

    /// <summary>Loads the initial engine before capture, reusing the service's Windows recognition flow.</summary>
    public DictationRecognitionSession(DictationLanguage language, SpeechRecognitionBackend backend,
        Func<DictationLanguage, SpeechRecognitionEngine> openWindows,
        Func<SpeechRecognitionEngine, Stream, CancellationToken, Task<string>> recognizeWindows)
    {
        _openWindows = openWindows;
        _recognizeWindows = recognizeWindows;
        _requested = (language, backend);
        LoadEngine(_requested);
    }

    /// <summary>Queues a language choice without touching a worker-owned native engine.</summary>
    public void ChangeLanguage(DictationLanguage language, SpeechRecognitionBackend backend)
    {
        lock (_selectionLock) _requested = (language, backend);
    }

    private (DictationLanguage Language, SpeechRecognitionBackend Backend) Selection
    {
        get { lock (_selectionLock) return _requested; }
    }

    /// <summary>Gets the processing bound for the latest selected engine.</summary>
    public TimeSpan CompletionTimeout => Selection.Backend == SpeechRecognitionBackend.Windows ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(5);

    /// <summary>Describes the initial engine after it has loaded successfully.</summary>
    public string Description => _windows?.RecognizerInfo.Culture.Name ?? (_loaded.Language == DictationLanguage.Auto
        ? "Auto English / Hebrew" : _loaded.Backend == SpeechRecognitionBackend.IvritAi ? "ivrit.ai Hebrew"
        : _loaded.Language == DictationLanguage.Hebrew ? "Whisper Hebrew" : "Whisper English");

    private void LoadEngine((DictationLanguage Language, SpeechRecognitionBackend Backend) choice)
    {
        if (!Enum.IsDefined(choice.Language)) throw new InvalidOperationException("Choose a valid dictation language in Configure.");
        if (choice.Language == DictationLanguage.Auto && choice.Backend != SpeechRecognitionBackend.WhisperCpp)
            throw new InvalidOperationException("Automatic dictation requires the bundled multilingual Whisper model.");
        _windows?.Dispose();
        _whisper?.Dispose();
        _windows = null;
        _whisper = null;
        if (choice.Backend == SpeechRecognitionBackend.Windows) _windows = _openWindows(choice.Language);
        else if (choice.Backend is SpeechRecognitionBackend.WhisperCpp or SpeechRecognitionBackend.IvritAi)
            _whisper = new WhisperSpeechRecognizer(choice.Language, choice.Backend);
        else throw new InvalidOperationException("Choose a valid dictation engine in Configure.");
        _loaded = choice;
    }

    /// <summary>Retries unfinalized audio when selection changes; Auto detects again at existing pause/window boundaries.</summary>
    public async Task<string> RecognizeAsync(MemoryStream audio, CancellationToken token)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token, timeout.Token);
        try { return await RecognizeSelectedAsync(audio, cancellation.Token); }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !token.IsCancellationRequested)
        {
            throw new TimeoutException("Dictation recognition took too long. Try a shorter recording.");
        }
    }

    private async Task<string> RecognizeSelectedAsync(MemoryStream audio, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var choice = Selection;
            try
            {
                if (_loaded != choice || (_windows is null && _whisper is null)) LoadEngine(choice);
                audio.Position = 0;
                string text;
                if (choice.Language == DictationLanguage.Auto)
                {
                    var bytes = audio.ToArray();
                    var phrases = new List<string>();
                    for (var offset = 0; offset < bytes.Length;)
                    {
                        token.ThrowIfCancellationRequested();
                        if (Selection != choice) break;
                        var length = AudioChunkPlanner.FindBoundary(bytes.AsSpan(offset), completed: true);
                        if (length == 0) throw new InvalidOperationException("Automatic dictation received incomplete PCM samples.");
                        using var chunk = new MemoryStream(bytes, offset, length, writable: false);
                        var phrase = _whisper!.Recognize(chunk, token);
                        if (!string.IsNullOrWhiteSpace(phrase)) phrases.Add(phrase);
                        offset += length;
                    }
                    text = string.Join(" ", phrases);
                }
                else text = _whisper is not null ? _whisper.Recognize(audio, token) : await _recognizeWindows(_windows!, audio, token);
                // Recognition completion is the finalization boundary; earlier delivered chunks stay untouched.
                if (Selection == choice) return text;
            }
            catch (Exception) when (!token.IsCancellationRequested && Selection != choice)
            {
                // An obsolete engine error must not prevent the newly requested choice from being tried.
            }
        }
    }

    /// <summary>Releases engines after the recognition worker has stopped.</summary>
    public void Dispose()
    {
        _windows?.Dispose();
        _whisper?.Dispose();
    }
}
