// Coordinates recording and read-aloud profiles within one shared floating pill.
namespace ClipSpeak;

/// <summary>Gives recording priority while retaining paused playback and transcript recovery.</summary>
internal sealed class ReadAloudPlaybackController : IDisposable
{
    private readonly SpeechService _speech;
    private readonly DictationPillForm _pill;
    private bool _recording;
    private DictationPillState _returnState = DictationPillState.Idle;

    /// <summary>Connects playback controls to the speech service on the owning UI thread.</summary>
    public ReadAloudPlaybackController(SpeechService speech, DictationPillForm recordingPill)
    {
        _speech = speech;
        _pill = recordingPill;
        _pill.PlaybackPreviousRequested += _speech.PreviousSentence;
        _pill.PlaybackNextRequested += _speech.NextSentence;
        _pill.PlaybackStopRequested += StopPlayback;
        _pill.PlaybackToggleRequested += _speech.TogglePause;
        _pill.PlaybackSpeedRequested += _speech.SetPlaybackSpeed;
        _speech.PlaybackChanged += UpdatePlayback;
    }

    /// <summary>Pauses active speech before capture and reserves the shared pill for recording.</summary>
    public void BeginRecording()
    {
        _recording = true;
        if (_speech.IsSpeaking && !_speech.IsPaused) _speech.TogglePause();
    }

    /// <summary>Restores paused playback controls after capture and dictation delivery finish.</summary>
    public void EndRecording()
    {
        if (!_recording) return;
        _recording = false;
        if (_speech.IsSpeaking) UpdatePlayback();
    }

    private void StopPlayback()
    {
        _speech.Stop();
        if (!_pill.KeepVisibleWhenIdle) _pill.Hide();
    }

    private void UpdatePlayback()
    {
        if (_recording)
        {
            // A read-aloud request during capture must not play into the microphone.
            if (_speech.IsSpeaking && !_speech.IsPaused) _speech.TogglePause();
            return;
        }
        if (!_speech.IsSpeaking)
        {
            if (_pill.State is DictationPillState.ReadingAloud or DictationPillState.PlaybackPaused)
                _pill.ShowStatus(_pill.HoldPreview ? _returnState : DictationPillState.Idle);
            return;
        }
        if (_pill.State is not (DictationPillState.ReadingAloud or DictationPillState.PlaybackPaused))
            _returnState = _pill.CanDismissPreview ? _pill.State : DictationPillState.Idle;
        _pill.ShowPlayback(_speech.IsPaused, _speech.PlaybackSpeed);
    }

    /// <summary>Disconnects playback notifications without disposing the shared pill.</summary>
    public void Dispose()
    {
        _speech.PlaybackChanged -= UpdatePlayback;
        _pill.PlaybackPreviousRequested -= _speech.PreviousSentence;
        _pill.PlaybackNextRequested -= _speech.NextSentence;
        _pill.PlaybackStopRequested -= StopPlayback;
        _pill.PlaybackToggleRequested -= _speech.TogglePause;
        _pill.PlaybackSpeedRequested -= _speech.SetPlaybackSpeed;
    }
}
