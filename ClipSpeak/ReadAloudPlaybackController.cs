// Connects speech playback to its own profile of the shared floating pill.
namespace ClipSpeak;

/// <summary>Keeps read-aloud controls available independently of recording and transcript recovery.</summary>
internal sealed class ReadAloudPlaybackController : IDisposable
{
    private readonly SpeechService _speech;
    private readonly DictationPillForm _recordingPill;
    private readonly DictationPillForm _pill = new();

    /// <summary>Connects playback controls to the speech service on the owning UI thread.</summary>
    public ReadAloudPlaybackController(SpeechService speech, DictationPillForm recordingPill)
    {
        _speech = speech;
        _recordingPill = recordingPill;
        _pill.PlaybackToggleRequested += _speech.TogglePause;
        _pill.PlaybackSpeedRequested += _speech.SetPlaybackSpeed;
        _speech.PlaybackChanged += UpdatePlayback;
        _recordingPill.VisibleChanged += AvoidOverlap;
    }

    private void UpdatePlayback()
    {
        if (!_speech.IsSpeaking)
        {
            _pill.ShowStatus(DictationPillState.Idle);
            return;
        }
        if (!_pill.Visible && _recordingPill.Visible && _pill.SavedPosition is null)
            _pill.SavedPosition = new Point(_recordingPill.Left, _recordingPill.Top - _recordingPill.Height - 8);
        _pill.ShowPlayback(_speech.IsPaused, _speech.PlaybackSpeed);
        AvoidOverlap(this, EventArgs.Empty);
    }

    private void AvoidOverlap(object? sender, EventArgs e)
    {
        if (!_pill.Visible || !_recordingPill.Visible || !_pill.Bounds.IntersectsWith(_recordingPill.Bounds)) return;
        var area = Screen.FromControl(_recordingPill).WorkingArea;
        var above = _recordingPill.Top - _pill.Height - 8;
        var top = above >= area.Top ? above : Math.Min(area.Bottom - _pill.Height, _recordingPill.Bottom + 8);
        _pill.Location = new Point(Math.Clamp(_recordingPill.Left, area.Left, Math.Max(area.Left, area.Right - _pill.Width)), top);
    }

    /// <summary>Disconnects playback notifications and releases the read-aloud pill.</summary>
    public void Dispose()
    {
        _speech.PlaybackChanged -= UpdatePlayback;
        _recordingPill.VisibleChanged -= AvoidOverlap;
        _pill.Dispose();
    }
}
