// Displays dictation progress above normal windows without taking keyboard focus.
using System.Drawing.Drawing2D;

namespace ClipSpeak;

/// <summary>A non-activating pill with idle microphone and recording stop controls.</summary>
internal sealed partial class DictationPillForm : Form
{
    private const string DictationAccessibleDescription = "Dictation progress. Drag the pill to move it. Click Auto, EN, or HE while idle or listening to choose the dictation language for unfinalized speech. Auto detects English and Hebrew. Click the idle microphone to start; during recording, click the square to stop or the X to cancel. During transcription, click the X to cancel processing. Click the idle speaker to read selected text. The dictation shortcut also starts and stops recording.";
    private AppThemePalette _palette = AppThemePalette.For(AppTheme.Dark);
    private readonly System.Windows.Forms.Timer _animation = new() { Interval = 40 };
    private readonly Font _labelFont = new("Segoe UI", 9.5f);
    private readonly ToolTip _toolTip = new();
    private readonly RecoveryEscapeShortcut _recoveryEscape;
    private readonly MicrophoneVolumeHistory _microphoneVolumes = new();
    private int _frame;
    private long _dismissAt;
    private bool _dragging;
    private bool _hasDragged;
    private Point _dragOffset;
    private Point _dragStart;
    private bool _keepVisibleWhenIdle;
    private readonly DictationPreviewBox _preview = new();
    private bool _previewEnabled;
    private DictationLanguage _transcriptLanguage;

    /// <summary>Requests a manual copy without changing the selected dictation delivery mode.</summary>
    public event Action<string>? CopyTranscriptRequested;

    /// <summary>Keeps an undelivered transcript available until it is copied/dismissed or a new session starts.</summary>
    public bool HoldPreview { get; set; }

    /// <summary>Allows recovery dismissal only after capture and delivery have finished.</summary>
    public bool CanDismissPreview => HoldPreview && State is (DictationPillState.Ready or DictationPillState.Inserted or DictationPillState.Empty or DictationPillState.Error);

    /// <summary>Clears a held transcript and returns to the configured idle state.</summary>
    public void DismissPreview()
    {
        if (!CanDismissPreview) return;
        BeginPreview(false);
        ShowStatus(DictationPillState.Idle);
    }

    /// <summary>Indicates that focus-sensitive typing paused while recording may continue.</summary>
    public bool TypingPaused { get; set; }

    /// <summary>Gets or sets the latest microphone activity status supplied during capture.</summary>
    public bool HasMicrophoneActivity { get; set; }

    /// <summary>Scrolls a measured microphone volume sample into the recording indicator.</summary>
    public void UpdateMicrophoneLevel(double level)
    {
        _microphoneVolumes.Add(level, Environment.TickCount64);
        Invalidate();
    }

    /// <summary>Indicates whether the preview contains text that can be recovered manually.</summary>
    public bool HasTranscript => _preview.TextLength > 0;

    /// <summary>Sets transcript direction for the next recording, including held recovery text.</summary>
    public DictationLanguage TranscriptLanguage
    {
        set
        {
            _transcriptLanguage = value;
            _preview.RightToLeft = value == DictationLanguage.Hebrew ? RightToLeft.Yes : RightToLeft.No;
        }
    }

    /// <summary>Enables a maximum-five-row preview for streaming sessions.</summary>
    public void BeginPreview(bool enabled)
    {
        _recoveryEscape.SetEnabled(false);
        HoldPreview = false;
        TypingPaused = false;
        HasMicrophoneActivity = false;
        _microphoneVolumes.Reset();
        _sessionLanguage = _selectedDictationLanguage;
        _previewEnabled = enabled;
        _preview.CanDismiss = false;
        _preview.Clear();
        UpdatePreviewLayout();
    }

    /// <summary>Updates live/final transcript text on the UI thread.</summary>
    public void UpdateTranscript(DictationTranscriptUpdate update)
    {
        _previewEnabled = true;
        if (_transcriptLanguage == DictationLanguage.Auto)
        {
            var firstLetter = update.Text.FirstOrDefault(char.IsLetter);
            _preview.RightToLeft = firstLetter is >= '\u0590' and <= '\u05FF' ? RightToLeft.Yes : RightToLeft.No;
        }
        _preview.UpdateTranscript(update);
        UpdatePreviewLayout();
        Invalidate();
    }

    private void UpdatePreviewLayout()
    {
        var expanded = _previewEnabled && State != DictationPillState.Idle && !IsPlayback;
        _preview.Visible = expanded;
        ClientSize = new Size(Pixels(expanded ? 420 : IsPlayback ? 418 : HasDictationTimer ? 376 : 312), Pixels(46) + (expanded ? _labelFont.Height * 5 + Pixels(14) : 0));
        _preview.Bounds = new Rectangle(Pixels(14), Pixels(48), ClientSize.Width - Pixels(28), _labelFont.Height * 5);
        if (Visible) Location = KeepVisible(Location);
    }

    /// <summary>Raised when the visible recording stop control is clicked.</summary>
    public event EventHandler? StopRequested;

    /// <summary>Raised when the recording or pending transcription should be discarded.</summary>
    public event EventHandler? CancelRequested;

    /// <summary>Raised when the idle microphone control is clicked.</summary>
    public event EventHandler? StartRequested;

    /// <summary>Requests the same selected-text reading action as the configured keyboard shortcut.</summary>
    public event EventHandler? ReadSelectionRequested;

    /// <summary>Controls idle visibility without interrupting a running recording or completion notice.</summary>
    public bool KeepVisibleWhenIdle
    {
        get => _keepVisibleWhenIdle;
        set
        {
            _keepVisibleWhenIdle = value;
            if (State == DictationPillState.Idle) ShowStatus(DictationPillState.Idle);
        }
    }

    /// <summary>Raised once when a user finishes moving the pill.</summary>
    public event EventHandler? UserPositionChanged;

    /// <summary>Gets or sets the preferred screen position; null uses the default placement.</summary>
    public Point? SavedPosition { get; set; }

    /// <summary>Gets the current visible dictation stage.</summary>
    public DictationPillState State { get; private set; } = DictationPillState.Idle;

    /// <summary>Creates a hidden indicator; showing it never activates its window.</summary>
    public DictationPillForm()
    {
        _recoveryEscape = new RecoveryEscapeShortcut(DismissPreview);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = _palette.Background;
        DoubleBuffered = true;
        Font = _labelFont;
        _preview.Font = _labelFont;
        _preview.CopyRequested += text => CopyTranscriptRequested?.Invoke(text);
        _preview.DismissRequested += DismissPreview;
        Controls.Add(_preview);
        AccessibleDescription = DictationAccessibleDescription;
        _animation.Tick += (_, _) =>
        {
            if (!HoldPreview && !_dragging && _dismissAt != 0 && Environment.TickCount64 >= _dismissAt)
            {
                ShowStatus(DictationPillState.Idle);
                return;
            }
            _frame++;
            Invalidate();
        };
    }

    /// <summary>Applies the selected colors to every pill profile and its transcript preview.</summary>
    public void ApplyTheme(AppTheme theme)
    {
        _palette = AppThemePalette.For(theme);
        BackColor = _palette.Background;
        ForeColor = _palette.Foreground;
        _preview.ApplyTheme(theme);
        if (ContextMenuStrip is { } menu) MenuStyling.ApplyTheme(menu, theme);
        if (_playbackSpeedMenu is { } speedMenu) MenuStyling.ApplyTheme(speedMenu, theme);
        if (_dictationLanguageMenu is { } languageMenu) MenuStyling.ApplyTheme(languageMenu, theme);
        Invalidate();
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        _recoveryEscape?.SetEnabled(Visible && CanDismissPreview);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return parameters;
        }
    }

    /// <summary>Shows a lifecycle stage; completion notices dismiss after four seconds.</summary>
    public void ShowStatus(DictationPillState state)
    {
        UpdateDictationTimer(state);
        State = state;
        if (state != DictationPillState.Idle) _dictationLanguageMenu?.Close();
        if (!IsPlayback)
        {
            AccessibleDescription = DictationAccessibleDescription;
            _playbackSpeedMenu?.Close();
        }
        _frame = 0;
        _dismissAt = state is DictationPillState.Ready or DictationPillState.Inserted or DictationPillState.Empty or DictationPillState.Error
            ? Environment.TickCount64 + 4000 : 0;
        _preview.CanDismiss = CanDismissPreview;
        UpdatePreviewLayout();
        AccessibleName = Caption;
        Text = Caption;
        if (state == DictationPillState.Idle && !KeepVisibleWhenIdle)
        {
            Hide();
            _animation.Stop();
            return;
        }
        if (!Visible || state == DictationPillState.Starting)
        {
            var area = Screen.FromHandle(ForegroundWindow.Current).WorkingArea;
            Location = SavedPosition is { } saved ? KeepVisible(saved)
                : new Point(area.Left + (area.Width - Width) / 2, area.Bottom - Height - Pixels(32));
            SavedPosition ??= Location;
            if (!Visible) Show();
        }
        _recoveryEscape.SetEnabled(Visible && CanDismissPreview);
        if (state == DictationPillState.Idle) _animation.Stop();
        else _animation.Start();
        Invalidate();
    }

    private string Caption => State switch
    {
        DictationPillState.ReadingAloud => "Reading aloud",
        DictationPillState.PlaybackPaused => "Paused",
        DictationPillState.Idle => "Start dictation",
        DictationPillState.Starting => "Starting…",
        DictationPillState.Listening => TypingPaused ? "Listening · typing paused" : "Listening",
        DictationPillState.Transcribing => "Transcribing…",
        DictationPillState.Copying => "Copying…",
        DictationPillState.Ready => "Ready to paste · Ctrl+V",
        DictationPillState.Inserted => "Text inserted",
        DictationPillState.Empty => "No speech recognized",
        _ => TypingPaused ? "Typing paused · see transcript" : "Dictation failed"
    };

    private int Pixels(double value) => (int)Math.Round(value * DeviceDpi / 96.0);

    private Rectangle SpeakerBounds => new(ClientSize.Width - Pixels(76), Pixels(7), Pixels(32), Pixels(32));

    private Rectangle CancelBounds => new(ClientSize.Width - Pixels(76), Pixels(7), Pixels(32), Pixels(32));

    private bool CanCancelDictation => State is DictationPillState.Listening or DictationPillState.Transcribing;

    private Rectangle StopBounds => new(ClientSize.Width - Pixels(40), Pixels(7), Pixels(32), Pixels(32));

    private Point KeepVisible(Point position)
    {
        var area = Screen.FromRectangle(new Rectangle(position, Size)).WorkingArea;
        return new Point(Math.Clamp(position.X, area.Left, Math.Max(area.Left, area.Right - Width)),
            Math.Clamp(position.Y, area.Top, Math.Max(area.Top, area.Bottom - Height)));
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        using var outline = RoundedOutline(new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        var previous = Region;
        Region = new Region(outline);
        previous?.Dispose();
    }

    private GraphicsPath RoundedOutline(Rectangle rectangle)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(rectangle.Height, _previewEnabled && State != DictationPillState.Idle && !IsPlayback ? Pixels(32) : rectangle.Height);
        path.AddArc(rectangle.Left, rectangle.Top, diameter, diameter, 180, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Top, diameter, diameter, 270, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rectangle.Left, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var outline = RoundedOutline(new Rectangle(1, 1, ClientSize.Width - 2, ClientSize.Height - 2));
        using var border = new Pen(_palette.Border, Pixels(1));
        graphics.DrawPath(border, outline);
        var middle = Pixels(23);
        if (IsPlayback)
        {
            DrawPlayback(graphics, middle);
            return;
        }
        if (State == DictationPillState.Idle)
        {
            using var dot = new SolidBrush(_palette.Muted);
            graphics.FillEllipse(dot, Pixels(28), middle - Pixels(4), Pixels(8), Pixels(8));
            var centre = StopBounds.Left + StopBounds.Width / 2;
            using var body = new Pen(_palette.Foreground, Pixels(6)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawLine(body, centre, middle - Pixels(8), centre, middle);
            using var microphone = new Pen(_palette.Foreground, Pixels(1.5)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawArc(microphone, centre - Pixels(7), middle - Pixels(8), Pixels(14), Pixels(16), 0, 180);
            graphics.DrawLine(microphone, centre - Pixels(7), middle - Pixels(5), centre - Pixels(7), middle);
            graphics.DrawLine(microphone, centre + Pixels(7), middle - Pixels(5), centre + Pixels(7), middle);
            graphics.DrawLine(microphone, centre, middle + Pixels(8), centre, middle + Pixels(12));
            graphics.DrawLine(microphone, centre - Pixels(4), middle + Pixels(12), centre + Pixels(4), middle + Pixels(12));
            var speakerCentre = SpeakerBounds.Left + SpeakerBounds.Width / 2;
            using var speaker = new Pen(_palette.Foreground, Pixels(1.5)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            graphics.DrawPolygon(speaker, new Point[]
            {
                new(speakerCentre - Pixels(8), middle - Pixels(3)), new(speakerCentre - Pixels(3), middle - Pixels(3)),
                new(speakerCentre + Pixels(2), middle - Pixels(8)), new(speakerCentre + Pixels(2), middle + Pixels(8)),
                new(speakerCentre - Pixels(3), middle + Pixels(3)), new(speakerCentre - Pixels(8), middle + Pixels(3))
            });
            graphics.DrawArc(speaker, speakerCentre - Pixels(1), middle - Pixels(5), Pixels(10), Pixels(10), -55, 110);
            graphics.DrawArc(speaker, speakerCentre - Pixels(3), middle - Pixels(9), Pixels(18), Pixels(18), -55, 110);
        }
        else if (State == DictationPillState.Listening)
        {
            // Bars always scroll recent measured volume, including quiet input.
            for (var i = 0; i < 5; i++)
            {
                var level = _microphoneVolumes.GetLevel(i, Environment.TickCount64);
                var height = Pixels(RecordingAnimation.VoiceBarHeight(level));
                using var bar = new Pen(Color.FromArgb(_palette.Muted.R + i * 15, _palette.Muted.G + i * 15, _palette.Muted.B + i * 15), Pixels(RecordingAnimation.VoiceBarWidth(level))) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                graphics.DrawLine(bar, Pixels(19 + i * 6), middle - height / 2, Pixels(19 + i * 6), middle + height / 2);
            }
            using var stopBrush = new SolidBrush(_palette.Foreground);
            var stop = StopBounds;
            graphics.FillRectangle(stopBrush, stop.Left + (stop.Width - Pixels(9)) / 2, middle - Pixels(4.5f), Pixels(9), Pixels(9));
        }
        else if (State is DictationPillState.Starting or DictationPillState.Transcribing or DictationPillState.Copying)
        {
            using var spinner = new Pen(_palette.Foreground, Pixels(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawArc(spinner, Pixels(23), middle - Pixels(9), Pixels(18), Pixels(18), _frame * 12 % 360, 240);
        }
        else
        {
            var ready = State is DictationPillState.Ready or DictationPillState.Inserted;
            using var marker = new Pen(ready ? _palette.Success : _palette.Warning, Pixels(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            if (ready)
            {
                var pulse = Pixels(1 + Math.Abs(Math.Sin(_frame * 0.12)));
                graphics.DrawEllipse(marker, Pixels(31) - Pixels(10) - pulse, middle - Pixels(10) - pulse, Pixels(20) + pulse * 2, Pixels(20) + pulse * 2);
                graphics.DrawLines(marker, new Point[] { new(Pixels(25), middle), new(Pixels(29), middle + Pixels(4)), new(Pixels(37), middle - Pixels(4)) });
            }
            else
            {
                graphics.DrawLine(marker, Pixels(32), middle - Pixels(7), Pixels(32), middle + Pixels(2));
                graphics.DrawEllipse(marker, Pixels(31), middle + Pixels(6), Pixels(2), Pixels(2));
            }
        }
        if (CanDismissPreview || CanCancelDictation)
        {
            var close = CanDismissPreview ? StopBounds : CancelBounds;
            var centre = close.Left + close.Width / 2;
            using var cross = new Pen(_palette.Foreground, Pixels(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawLine(cross, centre - Pixels(4), middle - Pixels(4), centre + Pixels(4), middle + Pixels(4));
            graphics.DrawLine(cross, centre - Pixels(4), middle + Pixels(4), centre + Pixels(4), middle - Pixels(4));
        }
        if (HasDictationTimer) DrawDictationTimer(graphics);
        if (HasDictationLanguageIndicator) DrawDictationLanguage(graphics);
        var textWidth = HasDictationTimer ? DictationTimerBounds.Left - Pixels(68)
            : HasDictationLanguageIndicator ? DictationLanguageBounds.Left - Pixels(68)
            : ClientSize.Width - Pixels(CanDismissPreview ? 104 : 78);
        TextRenderer.DrawText(graphics, Caption, _labelFont, new Rectangle(Pixels(64), 0, textWidth, Pixels(46)), _palette.Foreground, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
        {
            var pointer = PointToScreen(e.Location);
            var threshold = new Rectangle(_dragStart.X - SystemInformation.DragSize.Width / 2,
                _dragStart.Y - SystemInformation.DragSize.Height / 2, SystemInformation.DragSize.Width, SystemInformation.DragSize.Height);
            if (_hasDragged || !threshold.Contains(pointer))
            {
                _hasDragged = true;
                Location = new Point(pointer.X - _dragOffset.X, pointer.Y - _dragOffset.Y);
            }
            return;
        }
        if (IsPlayback)
        {
            UpdatePlaybackCursor(e.Location);
            return;
        }
        if (UpdateDictationLanguageCursor(e.Location)) return;
        var readSelection = State == DictationPillState.Idle && SpeakerBounds.Contains(e.Location);
        var action = (CanDismissPreview || State is DictationPillState.Idle or DictationPillState.Listening) && StopBounds.Contains(e.Location);
        var cancel = CanCancelDictation && CancelBounds.Contains(e.Location);
        Cursor = action || readSelection || cancel ? Cursors.Hand : Cursors.SizeAll;
        _toolTip.SetToolTip(this, cancel ? State == DictationPillState.Transcribing ? "Cancel transcription" : "Cancel recording" : readSelection ? "Read selected text" : action ? CanDismissPreview ? "Dismiss transcript" : State == DictationPillState.Idle ? "Start recording" : "Stop recording" : "Drag to move");
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        if (IsPlayback && HandlePlaybackClick(e.Location)) return;
        if (!IsPlayback && HandleDictationLanguageClick(e.Location)) return;
        if (State == DictationPillState.Idle && SpeakerBounds.Contains(e.Location))
        {
            ReadSelectionRequested?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (CanDismissPreview && StopBounds.Contains(e.Location))
        {
            DismissPreview();
            return;
        }
        if (State == DictationPillState.Idle && StopBounds.Contains(e.Location))
        {
            StartRequested?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (CanCancelDictation && CancelBounds.Contains(e.Location))
        {
            CancelRequested?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (State == DictationPillState.Listening && StopBounds.Contains(e.Location))
        {
            StopRequested?.Invoke(this, EventArgs.Empty);
            return;
        }
        _dragOffset = e.Location;
        _dragStart = PointToScreen(e.Location);
        _hasDragged = false;
        _dragging = true;
        Capture = true;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left) FinishDrag();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) FinishDrag();
    }

    /// <summary>Remembers the current location and notifies the existing settings save handler.</summary>
    public void RememberPosition()
    {
        SavedPosition = Location;
        UserPositionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void FinishDrag()
    {
        if (!_dragging) return;
        _dragging = false;
        Capture = false;
        if (_hasDragged)
        {
            Location = KeepVisible(Location);
            _hasDragged = false;
            RememberPosition();
        }
        if (_dismissAt != 0) _dismissAt = Environment.TickCount64 + 4000;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0021) // WM_MOUSEACTIVATE
        {
            m.Result = new IntPtr(3); // MA_NOACTIVATE: allow clicks without taking focus.
            return;
        }
        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dictationLanguageMenu?.Dispose();
            _playbackSpeedMenu?.Dispose();
            _recoveryEscape.Dispose();
            _animation.Dispose();
            _toolTip.Dispose();
            _labelFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
