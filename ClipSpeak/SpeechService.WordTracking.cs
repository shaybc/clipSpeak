// Maps native speech word events to the complete reading, including restarted streams.
namespace ClipSpeak;

internal sealed partial class SpeechService
{
    private static readonly Guid SpeechVoiceEvents = new("A372ACD1-3BEF-4BBD-8FFB-CB3E2B416AF8");
    private Action<int, object, int, int>? _wordHandler;
    private int _currentStreamNumber;
    private int _currentTextOffset;
    private int _nextSegmentOffset;

    /// <summary>Publishes word boundaries on the owning UI thread while word tracking is enabled.</summary>
    public event Action<SpeechWordRange>? WordChanged;

    /// <summary>Gets the exact prepared text supplied to the current read-aloud session.</summary>
    public string ReadingText { get; private set; } = string.Empty;

    /// <summary>Distinguishes consecutive readings, even when they contain identical text.</summary>
    public int ReadingSessionId { get; private set; }

    /// <summary>Gets the latest word in the complete prepared reading text.</summary>
    public SpeechWordRange CurrentWord { get; private set; }

    /// <summary>Subscribes to native word events only while a text window needs highlighting.</summary>
    public bool TrackWords
    {
        get => _wordHandler is not null;
        set
        {
            if (!IsAvailable || value == TrackWords) return;
            if (value)
            {
                Action<int, object, int, int> handler = OnReadingWord;
                ComEventsHelper.Combine(_voice!, SpeechVoiceEvents, 5, handler);
                _wordHandler = handler;
            }
            else
            {
                ComEventsHelper.Remove(_voice!, SpeechVoiceEvents, 5, _wordHandler!);
                _wordHandler = null;
            }
        }
    }

    private void BeginReadingText(string text)
    {
        ReadingText = text;
        ReadingSessionId++;
        CurrentWord = default;
        _currentStreamNumber = 0;
        _currentTextOffset = 0;
        _nextSegmentOffset = 0;
    }

    private void OnReadingWord(int streamNumber, object streamPosition, int position, int length)
    {
        if (IsPaused) return;
        UpdateReadingWord(streamNumber, position, length);
    }

    /// <summary>Refreshes the current word when the text view is reopened, including during a pause.</summary>
    public void RefreshCurrentWord()
    {
        if (!IsAvailable || !IsSpeaking) return;
        var status = _voiceType!.InvokeMember("Status", System.Reflection.BindingFlags.GetProperty, null, _voice, null);
        try
        {
            int Read(string name) => Convert.ToInt32(status!.GetType().InvokeMember(name, System.Reflection.BindingFlags.GetProperty, null, status, null));
            UpdateReadingWord(Read("CurrentStreamNumber"), Read("InputWordPosition"), Read("InputWordLength"));
        }
        finally
        {
            if (status is not null && Marshal.IsComObject(status)) Marshal.FinalReleaseComObject(status);
        }
    }

    private void UpdateReadingWord(int streamNumber, int position, int length)
    {
        if (_disposed || !IsSpeaking || streamNumber != _currentStreamNumber) return;
        if (position < 0 || position >= _currentText.Length || length <= 0) return;
        var start = _currentTextOffset + position;
        if (start >= ReadingText.Length) return;
        var word = new SpeechWordRange(start, Math.Min(length, ReadingText.Length - start));
        if (CurrentWord == word) return;
        CurrentWord = word;
        WordChanged?.Invoke(word);
    }
}
