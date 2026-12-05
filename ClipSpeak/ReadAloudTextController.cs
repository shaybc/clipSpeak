// Owns the optional reading text window without controlling speech transport.
namespace ClipSpeak;

/// <summary>Displays the current reading and allows dismissal without interrupting playback.</summary>
internal sealed class ReadAloudTextController : IDisposable
{
    private readonly SpeechService _speech;
    private ReadAloudTextForm? _window;
    private int _dismissedSessionId = -1;
    private bool _enabled;

    /// <summary>Observes speech playback and word boundaries on the owning UI thread.</summary>
    public ReadAloudTextController(SpeechService speech)
    {
        _speech = speech;
        _speech.PlaybackChanged += UpdatePlayback;
        _speech.WordChanged += UpdateWord;
    }

    /// <summary>Enables the optional window; enabling during playback opens the current reading.</summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            if (value) _dismissedSessionId = -1;
            UpdatePlayback();
        }
    }

    private void UpdatePlayback()
    {
        if (!_enabled || !_speech.IsSpeaking)
        {
            _window?.Close();
            _speech.TrackWords = false;
            return;
        }
        if (_dismissedSessionId == _speech.ReadingSessionId) return;
        if (_window is null)
        {
            _window = new ReadAloudTextForm(_speech.ReadingText);
            _window.FormClosed += (_, _) =>
            {
                _dismissedSessionId = _speech.ReadingSessionId;
                _window = null;
                _speech.TrackWords = false;
            };
            _speech.TrackWords = true;
            _window.Show();
            _window.HighlightWord(_speech.CurrentWord);
        }
        _window.SetPaused(_speech.IsPaused);
    }

    private void UpdateWord(SpeechWordRange word) => _window?.HighlightWord(word);

    /// <summary>Closes the text window and disconnects observers without stopping speech.</summary>
    public void Dispose()
    {
        _speech.PlaybackChanged -= UpdatePlayback;
        _speech.WordChanged -= UpdateWord;
        _window?.Close();
        _speech.TrackWords = false;
    }
}
