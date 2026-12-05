// Owns sentence-level transport while retaining the current reading session.
namespace ClipSpeak;

internal sealed partial class SpeechService
{
    private long _lastSentenceBackTime;
    private int _lastSentenceBackStart = -1;

    /// <summary>Advances one sentence, retaining pause state and clamping at the final sentence.</summary>
    public void NextSentence()
    {
        if (!IsAvailable || !IsSpeaking) return;
        var starts = SpeechSentenceBoundaries.FindStarts(ReadingText);
        if (starts.Length == 0) return;
        var index = FindCurrentSentence(starts);
        _lastSentenceBackStart = -1;
        if (index + 1 < starts.Length) SeekSentence(starts[index + 1]);
    }

    /// <summary>Restarts this sentence; another press within 1.5 seconds moves to the previous one.</summary>
    public void PreviousSentence()
    {
        if (!IsAvailable || !IsSpeaking) return;
        var starts = SpeechSentenceBoundaries.FindStarts(ReadingText);
        if (starts.Length == 0) return;
        var index = FindCurrentSentence(starts);
        var now = Environment.TickCount64;
        if (index > 0 && _lastSentenceBackStart == starts[index] && now - _lastSentenceBackTime <= 1500) index--;
        _lastSentenceBackTime = now;
        _lastSentenceBackStart = starts[index];
        SeekSentence(starts[index]);
    }

    private int FindCurrentSentence(int[] starts)
    {
        RefreshCurrentWord();
        var position = Math.Max(_currentTextOffset, CurrentWord.Start);
        var index = Array.BinarySearch(starts, position);
        return index >= 0 ? index : Math.Max(0, ~index - 1);
    }

    private void SeekSentence(int start)
    {
        // Purging a paused SAPI voice preserves its pause count; do not call Stop/BeginPlayback.
        _currentStreamNumber = 0;
        Invoke("Speak", string.Empty, (int)(SpeechVoiceSpeakFlags.Async | SpeechVoiceSpeakFlags.PurgeBeforeSpeak));
        _pendingSegments.Clear();
        StartReadingAt(start);
        var end = start;
        while (end < ReadingText.Length && !char.IsWhiteSpace(ReadingText[end])) end++;
        CurrentWord = new SpeechWordRange(start, end - start);
        WordChanged?.Invoke(CurrentWord);
        PlaybackChanged?.Invoke();
    }

    private void StartReadingAt(int start)
    {
        _currentTextOffset = start;
        _nextSegmentOffset = start;
        var text = ReadingText[start..];
        var segments = SpeechLanguageSegmenter.Split(text).ToArray();
        if (_readingLanguage.Length > 0 || !segments.Any(segment => segment.IsHebrew)
            || (_hebrewVoice is null && !_readingVoices.ContainsKey("he-IL")))
        {
            _voiceType!.InvokeMember("Voice", System.Reflection.BindingFlags.SetProperty, null, _voice, new[] { GetReadingVoice(false) });
            _currentText = text;
            _currentSpeakFlags = SpeechVoiceSpeakFlags.Async | SpeechVoiceSpeakFlags.PurgeBeforeSpeak;
            _currentStreamNumber = Convert.ToInt32(Invoke("Speak", text, (int)_currentSpeakFlags));
            return;
        }
        foreach (var segment in segments) _pendingSegments.Enqueue(segment);
        SpeakNextSegment();
    }
}
