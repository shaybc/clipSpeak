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
    private bool _attachToPill;
    private bool _positioning;
    private bool _pillMovedWithText;
    private bool _disposing;
    private bool _followReading = true;
    private AppTheme _theme = AppTheme.Dark;
    private Color _highlightColor = Color.FromArgb(80, 80, 80);

    /// <summary>Reports explicit user choices so the next reading can use the same visibility preference.</summary>
    public event Action<bool>? VisibilityPreferenceChanged;

    /// <summary>Reports the user's follow choice for persistence across readings.</summary>
    public event Action<bool>? FollowReadingPreferenceChanged;

    /// <summary>Applies the follow preference to current and future reading windows.</summary>
    public bool FollowReading
    {
        get => _followReading;
        set
        {
            _followReading = value;
            if (_window is not null) _window.FollowReading = value;
        }
    }

    /// <summary>Observes speech playback and word boundaries on the owning UI thread.</summary>
    public ReadAloudTextController(SpeechService speech) : this(speech, null) { }

    /// <summary>Connects the playback pill's text toggle to the optional text window.</summary>
    public ReadAloudTextController(SpeechService speech, DictationPillForm? pill)
    {
        _speech = speech;
        _pill = pill;
        if (_pill is not null)
        {
            _pill.PlaybackTextToggleRequested += ToggleWindow;
            _pill.LocationChanged += UpdateAttachedPosition;
            _pill.SizeChanged += UpdateAttachedPosition;
        }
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

    /// <summary>Positions the text window below the pill and follows pill movement only when enabled.</summary>
    public bool AttachToPill
    {
        get => _attachToPill;
        set
        {
            if (_attachToPill == value) return;
            _attachToPill = value;
            UpdateAttachedPosition(this, EventArgs.Empty);
        }
    }

    /// <summary>Applies the selected theme to current and future reading windows.</summary>
    public AppTheme Theme
    {
        get => _theme;
        set
        {
            _theme = value;
            _window?.ApplyTheme(value);
        }
    }

    /// <summary>Applies the saved highlight color to current and future text windows.</summary>
    public Color HighlightColor
    {
        get => _highlightColor;
        set
        {
            _highlightColor = value;
            if (_window is not null) _window.HighlightColor = value;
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
            _window = new ReadAloudTextForm(_speech.ReadingText) { HighlightColor = _highlightColor, FollowReading = _followReading };
            _window.FollowReadingChanged += follow =>
            {
                if (_followReading == follow) return;
                _followReading = follow;
                FollowReadingPreferenceChanged?.Invoke(follow);
            };
            _window.ApplyTheme(_theme);
            _window.SizeChanged += UpdateAttachedPosition;
            _window.LocationChanged += MovePillWithText;
            _window.ResizeEnd += RememberAttachedPosition;
            _window.FormClosed += (_, e) =>
            {
                _showForSession = false;
                _window = null;
                _pillMovedWithText = false;
                _speech.TrackWords = false;
                UpdateChevron(false);
                if (e.CloseReason == CloseReason.UserClosing && _speech.IsSpeaking && !_disposing)
                    RememberVisibilityPreference(false);
            };
        }
        if (!_window.Visible)
        {
            _speech.TrackWords = true;
            _speech.RefreshCurrentWord();
            if (AttachToPill && _pill is not null)
            {
                _window.StartPosition = FormStartPosition.Manual;
                PositionAttachedWindow();
            }
            _window.Show();
            UpdateAttachedPosition(this, EventArgs.Empty);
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
        RememberVisibilityPreference(_showForSession);
    }

    private void RememberVisibilityPreference(bool visible)
    {
        if (_enabled == visible) return;
        _enabled = visible;
        VisibilityPreferenceChanged?.Invoke(visible);
    }

    private void UpdateAttachedPosition(object? sender, EventArgs e)
    {
        if (_window?.Visible == true) PositionAttachedWindow();
    }

    private void PositionAttachedWindow()
    {
        if (!AttachToPill || _positioning || _pill is null || _window is null) return;
        _positioning = true;
        try
        {
            ReadAloudTextPlacement.PositionBelowPill(_pill, _window);
        }
        finally
        {
            _positioning = false;
        }
    }

    private void MovePillWithText(object? sender, EventArgs e)
    {
        if (!AttachToPill || _positioning || _pill is null || _window?.Visible != true) return;
        _positioning = true;
        try
        {
            var previous = _pill.Location;
            ReadAloudTextPlacement.PositionPillAboveText(_pill, _window);
            _pillMovedWithText |= _pill.Location != previous;
        }
        finally
        {
            _positioning = false;
        }
    }

    private void RememberAttachedPosition(object? sender, EventArgs e)
    {
        var moved = _pillMovedWithText;
        _pillMovedWithText = false;
        if (moved && AttachToPill) _pill?.RememberPosition();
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
        _disposing = true;
        _speech.PlaybackChanged -= UpdatePlayback;
        _speech.WordChanged -= UpdateWord;
        if (_pill is not null)
        {
            _pill.PlaybackTextToggleRequested -= ToggleWindow;
            _pill.LocationChanged -= UpdateAttachedPosition;
            _pill.SizeChanged -= UpdateAttachedPosition;
        }
        _window?.Close();
        _speech.TrackWords = false;
        UpdateChevron(false);
    }
}
