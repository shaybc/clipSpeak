// Presents a separate read-aloud text window with optional automatic following.
namespace ClipSpeak;

/// <summary>A dismissible text view whose lifetime is independent of playback controls.</summary>
internal sealed class ReadAloudTextForm : Form
{
    private readonly ReadAloudTextBox _text = new() { Dock = DockStyle.Fill };
    private readonly CheckBox _follow = new() { Text = "Follow reading", Checked = true, AutoSize = true };
    private readonly Label _status = new() { Text = "Reading aloud", AutoSize = true, Margin = new Padding(0, 5, 24, 0) };
    private readonly Font _readingFont = new("Segoe UI", 11);

    /// <summary>Creates a text view of the prepared speech text, including English and Hebrew.</summary>
    public ReadAloudTextForm(string text)
    {
        Text = "Read aloud";
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(680, 400);
        MinimumSize = new Size(400, 220);
        Padding = new Padding(16);
        Font = _readingFont;
        BackColor = Color.FromArgb(46, 46, 46);
        ForeColor = Color.FromArgb(235, 235, 235);
        _text.LoadReadingText(text);
        _follow.CheckedChanged += (_, _) => _text.FollowReading = _follow.Checked;
        _text.UserScrolled += () => _follow.Checked = false;
        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, WrapContents = false };
        toolbar.Controls.AddRange([_status, _follow]);
        Controls.Add(_text);
        Controls.Add(toolbar);
        AccessibleDescription = "Text being read aloud. The current word is highlighted. Closing this window does not stop playback.";
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        var darkMode = 1;
        DwmSetWindowAttribute(Handle, 20, ref darkMode, sizeof(int));
        var captionColor = ColorTranslator.ToWin32(BackColor);
        DwmSetWindowAttribute(Handle, 35, ref captionColor, sizeof(int));
        var textColor = ColorTranslator.ToWin32(ForeColor);
        DwmSetWindowAttribute(Handle, 36, ref textColor, sizeof(int));
    }

    protected override bool ShowWithoutActivation => true;

    /// <summary>Updates the playback caption while retaining the current highlighted word.</summary>
    public void SetPaused(bool paused)
    {
        _status.Text = paused ? "Paused" : "Reading aloud";
        Text = paused ? "Read aloud — Paused" : "Read aloud";
    }

    /// <summary>Highlights a word reported in the original prepared text's UTF-16 coordinates.</summary>
    public void HighlightWord(SpeechWordRange word) => _text.HighlightWord(word);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _readingFont.Dispose();
    }
}
