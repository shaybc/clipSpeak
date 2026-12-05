// Highlights spoken words without replacing the text or disturbing manual scrolling.
namespace ClipSpeak;

/// <summary>A bidirectional reading view that updates only the old and new word formatting.</summary>
internal sealed class ReadAloudTextBox : RichTextBox
{
    private int[] _removedCarriageReturns = [];
    private int _displayLength;
    private SpeechWordRange _highlight;
    private SpeechWordRange _currentWord;
    private bool _followReading = true;
    private Color _highlightColor = Color.FromArgb(80, 80, 80);

    /// <summary>Reports explicit scrolling so automatic following can be suspended.</summary>
    public event Action? UserScrolled;

    /// <summary>Sets the highlight background and refreshes the current word while preserving selection and scroll.</summary>
    public Color HighlightColor
    {
        get => _highlightColor;
        set
        {
            var color = Color.FromArgb(value.R, value.G, value.B);
            if (_highlightColor == color) return;
            _highlightColor = color;
            if (_highlight.Length == 0) return;
            var start = SelectionStart;
            var length = SelectionLength;
            var topLine = FirstVisibleLine();
            Select(_highlight.Start, _highlight.Length);
            SelectionBackColor = _highlightColor;
            SelectionColor = HighlightForeground;
            Select(start, length);
            RestoreTopLine(topLine);
        }
    }

    private Color HighlightForeground => _highlightColor.R * 299 + _highlightColor.G * 587 + _highlightColor.B * 114 >= 128000
        ? Color.FromArgb(30, 30, 30) : Color.FromArgb(235, 235, 235);

    /// <summary>Enables highlighting and automatic scrolling; disabling clears the current highlight.</summary>
    public bool FollowReading
    {
        get => _followReading;
        set
        {
            if (_followReading == value) return;
            _followReading = value;
            if (value)
            {
                HighlightWord(_currentWord);
                if (_highlight.Length > 0) FollowCurrentWord();
            }
            else if (_highlight.Length > 0)
            {
                var start = SelectionStart;
                var length = SelectionLength;
                var topLine = FirstVisibleLine();
                Select(_highlight.Start, _highlight.Length);
                SelectionBackColor = BackColor;
                SelectionColor = ForeColor;
                _highlight = default;
                Select(start, length);
                RestoreTopLine(topLine);
            }
        }
    }

    /// <summary>Creates a selectable, read-only text view with native English/Hebrew rendering.</summary>
    public ReadAloudTextBox()
    {
        ReadOnly = true;
        WordWrap = true;
        DetectUrls = false;
        BorderStyle = BorderStyle.None;
        ScrollBars = RichTextBoxScrollBars.Vertical;
        BackColor = Color.FromArgb(46, 46, 46);
        ForeColor = Color.FromArgb(235, 235, 235);
        AccessibleName = "Text being read aloud";
    }

    /// <summary>Recolors the reading text while preserving the selected highlight, current word, and viewport.</summary>
    public void ApplyTheme(AppTheme theme)
    {
        var palette = AppThemePalette.For(theme);
        if (BackColor == palette.Background && ForeColor == palette.Foreground) return;
        var start = SelectionStart;
        var length = SelectionLength;
        var topLine = FirstVisibleLine();
        BackColor = palette.Background;
        ForeColor = palette.Foreground;
        SelectAll();
        SelectionBackColor = BackColor;
        SelectionColor = ForeColor;
        if (_highlight.Length > 0)
        {
            Select(_highlight.Start, _highlight.Length);
            SelectionBackColor = HighlightColor;
            SelectionColor = HighlightForeground;
        }
        Select(start, length);
        RestoreTopLine(topLine);
    }

    /// <summary>Loads the prepared text once and maps Windows CRLF offsets to RichEdit's LF offsets.</summary>
    public void LoadReadingText(string text)
    {
        _removedCarriageReturns = Enumerable.Range(0, Math.Max(0, text.Length - 1))
            .Where(index => text[index] == '\r' && text[index + 1] == '\n').ToArray();
        var firstLetter = text.FirstOrDefault(char.IsLetter);
        RightToLeft = firstLetter is >= '\u0590' and <= '\u05FF' or >= '\uFB1D' and <= '\uFB4F' ? RightToLeft.Yes : RightToLeft.No;
        Text = text.Replace("\r\n", "\n");
        _displayLength = TextLength;
        _highlight = default;
        _currentWord = default;
    }

    /// <summary>Changes only the previous and current word backgrounds while retaining the user's selection.</summary>
    public void HighlightWord(SpeechWordRange word)
    {
        _currentWord = word;
        if (!FollowReading) return;
        if (word.Start < 0 || word.Length <= 0) return;
        var start = Math.Clamp(ToDisplayOffset(word.Start), 0, _displayLength);
        var end = Math.Clamp(ToDisplayOffset(word.Start + word.Length), start, _displayLength);
        var next = new SpeechWordRange(start, end - start);
        if (next.Length == 0 || next == _highlight) return;
        var selectionStart = SelectionStart;
        var selectionLength = SelectionLength;
        var topLine = FirstVisibleLine();
        if (_highlight.Length > 0)
        {
            Select(_highlight.Start, _highlight.Length);
            SelectionBackColor = BackColor;
            SelectionColor = ForeColor;
        }
        Select(next.Start, next.Length);
        SelectionBackColor = HighlightColor;
        SelectionColor = HighlightForeground;
        _highlight = next;
        if (FollowReading)
        {
            ScrollToCaret();
            topLine = FirstVisibleLine();
        }
        Select(selectionStart, selectionLength);
        RestoreTopLine(topLine);
    }

    private int ToDisplayOffset(int sourceOffset)
    {
        var found = Array.BinarySearch(_removedCarriageReturns, sourceOffset);
        return sourceOffset - (found >= 0 ? found : ~found);
    }

    private void FollowCurrentWord()
    {
        var start = SelectionStart;
        var length = SelectionLength;
        Select(_highlight.Start, _highlight.Length);
        ScrollToCaret();
        var topLine = FirstVisibleLine();
        Select(start, length);
        RestoreTopLine(topLine);
    }

    private int FirstVisibleLine() => IsHandleCreated ? SendMessage(Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32() : 0;

    private void RestoreTopLine(int line)
    {
        if (IsHandleCreated) SendMessage(Handle, 0x00B6, IntPtr.Zero, new IntPtr(line - FirstVisibleLine()));
    }

    protected override void WndProc(ref Message message)
    {
        var userScroll = message.Msg is 0x0115 or 0x020A;
        base.WndProc(ref message);
        if (userScroll) UserScrolled?.Invoke();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End or Keys.Up or Keys.Down)
            UserScrolled?.Invoke();
        base.OnKeyDown(e);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr first, IntPtr second);
}
