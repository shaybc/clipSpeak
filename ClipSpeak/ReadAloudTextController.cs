// Owns the optional reading text window without controlling speech transport.
namespace ClipSpeak;

/// <summary>Displays the current reading and allows dismissal without interrupting playback.</summary>
internal sealed class ReadAloudTextController : IDisposable
{
    private readonly SpeechService _speech;
    private readonly DictationPillForm? _pill;
    private ReadAloudTextForm? _window;
    private int _sessionId = -1;
    private bool _showForSession;
    private bool _enabled;

    /// <summary>Observes speech playback and word boundaries on the owning UI thread.</summary>
    public ReadAloudTextController(SpeechService speech) : this(speech, null) { }

    /// <summary>Connects the playback pill's text toggle to the optional text window.</summary>
    public ReadAloudTextController(SpeechService speech, DictationPillForm? pill)
    {
        _speech = speech;
        _pill = pill;
        if (_pill is not null) _pill.PlaybackTextToggleRequested += ToggleWindow;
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
            if (_speech.IsSpeaking)
            {
                _sessionId = _speech.ReadingSessionId;
                _showForSession = value;
            }
            if (!value) _window?.Close();
            UpdatePlayback();
        }
    }

    private void UpdatePlayback()
    {
        if (!_speech.IsSpeaking)
        {
            _window?.Close();
            _speech.TrackWords = false;
            UpdateChevron(false);
            return;
        }
        if (_sessionId != _speech.ReadingSessionId)
        {
            _sessionId = _speech.ReadingSessionId;
            _showForSession = _enabled;
        }
        if (!_showForSession)
        {
            _window?.Hide();
            _speech.TrackWords = false;
            UpdateChevron(false);
            return;
        }
        if (_window is null)
        {
            _window = new ReadAloudTextForm(_speech.ReadingText);
            _window.FormClosed += (_, _) =>
            {
                _showForSession = false;
                _window = null;
                _speech.TrackWords = false;
                UpdateChevron(false);
            };
        }
        if (!_window.Visible)
        {
            _speech.TrackWords = true;
            _speech.RefreshCurrentWord();
            _window.Show();
            _window.HighlightWord(_speech.CurrentWord);
        }
        _window.SetPaused(_speech.IsPaused);
        UpdateChevron(true);
    }

    private void ToggleWindow()
    {
        if (!_speech.IsSpeaking) return;
        _sessionId = _speech.ReadingSessionId;
        _showForSession = _window?.Visible != true;
        UpdatePlayback();
    }

    private void UpdateChevron(bool visible)
    {
        if (_pill is not null) _pill.ReadAloudTextVisible = visible;
    }

    private void UpdateWord(SpeechWordRange word)
    {
        if (_window?.Visible == true) _window.HighlightWord(word);
    }

    /// <summary>Closes the text window and disconnects observers without stopping speech.</summary>
    public void Dispose()
    {
        _speech.PlaybackChanged -= UpdatePlayback;
        _speech.WordChanged -= UpdateWord;
        if (_pill is not null) _pill.PlaybackTextToggleRequested -= ToggleWindow;
        _window?.Close();
        _speech.TrackWords = false;
        UpdateChevron(false);
    }
}
