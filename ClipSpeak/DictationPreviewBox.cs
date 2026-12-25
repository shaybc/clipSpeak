// Shows a bounded, scrollable live transcript without requiring keyboard focus.
using System.Runtime.InteropServices;

namespace ClipSpeak;

/// <summary>A read-only transcript view with distinct provisional text and manual recovery actions.</summary>
internal sealed class DictationPreviewBox : RichTextBox
{
    private AppThemePalette _palette = AppThemePalette.For(AppTheme.Dark);
    private int _provisionalLength;
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolStripMenuItem _dismiss = new("Dismiss preview");

    /// <summary>Requests an explicit user-initiated copy of the displayed transcript.</summary>
    public event Action<string>? CopyRequested;
    /// <summary>Requests dismissal of a held error transcript.</summary>
    public event Action? DismissRequested;
    /// <summary>Allows dismissal only when the transcript is being held for recovery.</summary>
    public bool CanDismiss { get; set; }

    /// <summary>Creates a selectable transcript area with vertical scrolling.</summary>
    public DictationPreviewBox()
    {
        ReadOnly = true;
        BorderStyle = BorderStyle.None;
        ScrollBars = RichTextBoxScrollBars.Vertical;
        WordWrap = true;
        DetectUrls = false;
        TabStop = false;
        BackColor = _palette.Background;
        ForeColor = _palette.Foreground;
        var copy = new ToolStripMenuItem("Copy transcript");
        copy.Click += (_, _) => { if (TextLength > 0) CopyRequested?.Invoke(Text); };
        _dismiss.Click += (_, _) => DismissRequested?.Invoke();
        _menu.Items.Add(copy);
        _menu.Items.Add(_dismiss);
        _menu.Opening += (_, _) => { copy.Enabled = TextLength > 0; _dismiss.Enabled = CanDismiss; };
        ContextMenuStrip = _menu;
    }

    /// <summary>Replaces the draft while retaining finalized text; preserves scrolling when reading older rows.</summary>
    public void UpdateTranscript(DictationTranscriptUpdate update)
    {
        var topLine = IsHandleCreated ? SendMessage(Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32() : 0;
        var atEnd = TextLength == 0 || GetCharIndexFromPosition(new Point(ClientSize.Width - 5, ClientSize.Height - 5)) >= TextLength - 2;
        var selection = SelectionStart;
        Text = update.Text;
        _provisionalLength = string.IsNullOrWhiteSpace(update.ProvisionalText) ? 0 : update.ProvisionalText.Length;
        SelectAll();
        SelectionAlignment = RightToLeft == RightToLeft.Yes ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        SelectionColor = _palette.Foreground;
        if (!string.IsNullOrWhiteSpace(update.ProvisionalText))
        {
            Select(TextLength - update.ProvisionalText.Length, update.ProvisionalText.Length);
            SelectionColor = _palette.Draft;
        }
        Select(atEnd ? TextLength : Math.Min(selection, TextLength), 0);
        if (atEnd) ScrollToCaret();
        else if (IsHandleCreated)
        {
            var current = SendMessage(Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32();
            SendMessage(Handle, 0x00B6, IntPtr.Zero, new IntPtr(topLine - current));
        }
    }

    /// <summary>Recolors the transcript while preserving provisional text, selection, and scrolling.</summary>
    public void ApplyTheme(AppTheme theme)
    {
        _palette = AppThemePalette.For(theme);
        var start = SelectionStart;
        var length = SelectionLength;
        var topLine = IsHandleCreated ? SendMessage(Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32() : 0;
        BackColor = _palette.Background;
        ForeColor = _palette.Foreground;
        SelectAll();
        SelectionColor = _palette.Foreground;
        if (_provisionalLength > 0 && _provisionalLength <= TextLength)
        {
            Select(TextLength - _provisionalLength, _provisionalLength);
            SelectionColor = _palette.Draft;
        }
        Select(start, length);
        if (IsHandleCreated)
        {
            var current = SendMessage(Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero).ToInt32();
            SendMessage(Handle, 0x00B6, IntPtr.Zero, new IntPtr(topLine - current));
        }
        MenuStyling.ApplyTheme(_menu, theme);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _menu.Dispose();
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr first, IntPtr second);
}
