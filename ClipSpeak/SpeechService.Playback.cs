// Owns read-aloud playback state and SAPI transport controls.
using System.Reflection;

namespace ClipSpeak;

internal sealed partial class SpeechService
{
    private string _currentText = string.Empty;
    private SpeechVoiceSpeakFlags _currentSpeakFlags;

    /// <summary>Reports playback start, completion, pause, resume and speed changes on the UI thread.</summary>
    public event Action? PlaybackChanged;

    /// <summary>Indicates that speech is playing or paused with text remaining.</summary>
    public bool IsSpeaking { get; private set; }

    /// <summary>Indicates that the current speech position is held until resumed.</summary>
    public bool IsPaused { get; private set; }

    /// <summary>Gets the requested speed; Windows voices approximate these multipliers.</summary>
    public double PlaybackSpeed { get; private set; } = 1;

    /// <summary>Pauses or resumes the current reading without discarding queued language segments.</summary>
    public void TogglePause()
    {
        if (!IsAvailable || !IsSpeaking) return;
        Invoke(IsPaused ? "Resume" : "Pause");
        IsPaused = !IsPaused;
        PlaybackChanged?.Invoke();
    }

    /// <summary>Changes the speed of remaining speech, retaining the current word and pause state.</summary>
    public void SetPlaybackSpeed(double speed)
    {
        if (!IsAvailable || speed is < 0.5 or > 2 || !double.IsFinite(speed)) return;
        if (PlaybackSpeed == speed) return;
        // SAPI rates are engine-dependent, so multipliers are approximate presets.
        var rate = (int)Math.Round(10 * Math.Log(speed, 3));
        _voiceType!.InvokeMember("Rate", BindingFlags.SetProperty, null, _voice, new object[] { rate });
        PlaybackSpeed = speed;
        if (IsSpeaking && _currentText.Length > 0 && !(bool)Invoke("WaitUntilDone", 0)!)
        {
            var status = _voiceType.InvokeMember("Status", BindingFlags.GetProperty, null, _voice, null);
            try
            {
                var position = Convert.ToInt32(status!.GetType().InvokeMember("InputWordPosition", BindingFlags.GetProperty, null, status, null));
                _currentText = _currentText[Math.Clamp(position, 0, _currentText.Length)..];
                // A new stream applies Rate immediately; a paused voice stays paused.
                Invoke("Speak", _currentText, (int)(_currentSpeakFlags | SpeechVoiceSpeakFlags.PurgeBeforeSpeak));
            }
            finally
            {
                if (status is not null && Marshal.IsComObject(status)) Marshal.FinalReleaseComObject(status);
            }
        }
        PlaybackChanged?.Invoke();
    }

    private void BeginPlayback()
    {
        IsSpeaking = true;
        IsPaused = false;
        _segmentTimer.Start();
        PlaybackChanged?.Invoke();
    }

    private void EndPlayback()
    {
        var changed = IsSpeaking || IsPaused;
        IsSpeaking = false;
        IsPaused = false;
        _currentText = string.Empty;
        if (changed) PlaybackChanged?.Invoke();
    }
}
