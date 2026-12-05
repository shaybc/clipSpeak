using System.Reflection;

namespace ClipSpeak;

internal sealed partial class SpeechService : IDisposable
{
    private readonly object? _voice;
    private readonly Type? _voiceType;
    private readonly object? _defaultVoice;
    private readonly object? _hebrewVoice;
    private readonly System.Windows.Forms.Timer _segmentTimer = new() { Interval = 30 };
    private readonly Queue<(string Text, bool IsHebrew)> _pendingSegments = new();
    private bool _disposed;

    public SpeechService()
    {
        _segmentTimer.Tick += (_, _) => ContinueSpeaking();
        _voiceType = Type.GetTypeFromProgID("SAPI.SpVoice");
        _voice = _voiceType is null ? null : Activator.CreateInstance(_voiceType);
        if (IsAvailable)
        {
            _defaultVoice = _voiceType!.InvokeMember("Voice", BindingFlags.GetProperty, null, _voice, null);
            _hebrewVoice = InstalledSpeechVoices.OpenHebrewVoice();
        }
    }

    public bool IsAvailable => _voice is not null && _voiceType is not null;

    public void SpeakAsync(string text)
    {
        if (!IsAvailable)
        {
            return;
        }

        Stop();
        BeginReadingText(text);
        var segments = SpeechLanguageSegmenter.Split(text).ToArray();
        if (_hebrewVoice is null || !segments.Any(segment => segment.IsHebrew))
        {
            _voiceType!.InvokeMember("Voice", BindingFlags.SetProperty, null, _voice, new[] { _defaultVoice });
            _currentText = text;
            _currentSpeakFlags = SpeechVoiceSpeakFlags.Async | SpeechVoiceSpeakFlags.PurgeBeforeSpeak;
            _currentStreamNumber = Convert.ToInt32(Invoke("Speak", text, (int)_currentSpeakFlags));
            BeginPlayback();
            return;
        }

        foreach (var segment in segments)
        {
            _pendingSegments.Enqueue(segment);
        }
        SpeakNextSegment();
        BeginPlayback();
    }

    public void Stop()
    {
        _segmentTimer.Stop();
        _pendingSegments.Clear();
        if (!IsAvailable)
        {
            return;
        }

        Invoke("Speak", string.Empty, (int)(SpeechVoiceSpeakFlags.Async | SpeechVoiceSpeakFlags.PurgeBeforeSpeak));
        if (IsPaused) Invoke("Resume");
        EndPlayback();
    }

    private void ContinueSpeaking()
    {
        if (IsPaused) return;
        // Poll without blocking the UI; all COM access stays on the owning UI thread.
        if ((bool)Invoke("WaitUntilDone", 0)!)
        {
            SpeakNextSegment();
        }
    }

    private void SpeakNextSegment()
    {
        if (!_pendingSegments.TryDequeue(out var segment))
        {
            _segmentTimer.Stop();
            EndPlayback();
            return;
        }

        _currentStreamNumber = 0;
        var voice = segment.IsHebrew ? _hebrewVoice : _defaultVoice;
        _voiceType!.InvokeMember("Voice", BindingFlags.SetProperty, null, _voice, new[] { voice });
        _currentTextOffset = _nextSegmentOffset;
        _nextSegmentOffset += segment.Text.Length;
        _currentText = segment.Text;
        _currentSpeakFlags = SpeechVoiceSpeakFlags.Async | SpeechVoiceSpeakFlags.IsNotXml;
        _currentStreamNumber = Convert.ToInt32(Invoke("Speak", segment.Text, (int)_currentSpeakFlags));
    }

    private object? Invoke(string methodName, params object[] args)
    {
        return _voiceType!.InvokeMember(
            methodName,
            BindingFlags.InvokeMethod,
            binder: null,
            target: _voice,
            args: args);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();
        TrackWords = false;
        _segmentTimer.Dispose();
        if (_voice is not null)
        {
            Marshal.FinalReleaseComObject(_voice);
        }
        if (_hebrewVoice is not null)
        {
            Marshal.FinalReleaseComObject(_hebrewVoice);
        }
        if (_defaultVoice is not null)
        {
            Marshal.FinalReleaseComObject(_defaultVoice);
        }

        _disposed = true;
    }
}

[Flags]
internal enum SpeechVoiceSpeakFlags
{
    Async = 1,
    PurgeBeforeSpeak = 2,
    IsNotXml = 16
}
