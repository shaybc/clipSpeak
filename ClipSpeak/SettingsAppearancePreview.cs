// Previews appearance changes without creating playback, recording, or floating windows.
using System.Drawing.Drawing2D;

namespace ClipSpeak;

/// <summary>An embedded preview of the pill and highlighted reading text.</summary>
internal sealed class SettingsAppearancePreview : Panel
{
    private readonly Label _heading = new() { Text = "Live preview", AutoSize = true, Location = new Point(22, 20), Font = new Font("Segoe UI", 13, FontStyle.Bold) };
    private readonly Label _hint = new() { Text = "Appearance preview · no audio", AutoSize = true, Location = new Point(22, 52), ForeColor = SystemColors.GrayText };
    private readonly Panel _reading = new() { Padding = new Padding(16), BorderStyle = BorderStyle.FixedSingle };
    private readonly Label _caption = new() { Text = "Read aloud — Paused", Dock = DockStyle.Top, Height = 40 };
    private readonly Label _follow = new() { Text = "☑  Follow reading", Dock = DockStyle.Bottom, Height = 32 };
    private readonly ReadAloudTextBox _text = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 12), TabStop = false };
    private AppTheme _theme;
    private const string Sample = "A clear voice, at your own pace.\n\nKeep reading from where you paused.\n\nקוראים בקצב שלך, מילה אחר מילה.";

    /// <summary>Creates a static sample using the same text rendering as the reading window.</summary>
    public SettingsAppearancePreview()
    {
        DoubleBuffered = true;
        _text.LoadReadingText(Sample);
        _reading.Controls.Add(_text);
        _reading.Controls.Add(_caption);
        _reading.Controls.Add(_follow);
        Controls.AddRange([_heading, _hint, _reading]);
        AccessibleName = "Live appearance preview";
        Resize += (_, _) => _reading.Bounds = new Rectangle(22, 178, Math.Max(10, ClientSize.Width - 44), Math.Max(10, ClientSize.Height - 202));
    }

    /// <summary>Immediately previews the selected theme and spoken-word highlight color.</summary>
    public void UpdatePreview(AppTheme theme, Color highlight)
    {
        _theme = theme;
        var palette = AppThemePalette.For(theme);
        BackColor = theme == AppTheme.Light ? Color.FromArgb(232, 240, 249) : Color.FromArgb(23, 32, 42);
        ForeColor = palette.Foreground;
        _heading.ForeColor = _caption.ForeColor = palette.Foreground;
        _follow.ForeColor = palette.Foreground;
        _hint.ForeColor = palette.Muted;
        _heading.BackColor = _hint.BackColor = BackColor;
        _reading.BackColor = _caption.BackColor = palette.Background;
        _follow.BackColor = palette.Background;
        _text.ApplyTheme(theme);
        _text.HighlightColor = highlight;
        _text.FollowReading = true;
        _text.HighlightWord(new SpeechWordRange(8, 5));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var palette = AppThemePalette.For(_theme);
        using var border = new Pen(SettingsScreenStyle.Border(_theme));
        g.DrawRoundedRectangle(border, new RectangleF(.5f, .5f, Width - 1, Height - 1), 10);
        var width = Math.Min(418f, ClientSize.Width - 44f);
        if (width <= 0) return;
        var state = g.Save();
        g.TranslateTransform(22, 104);
        g.ScaleTransform(width / 418f, width / 418f);
        using var surface = new SolidBrush(palette.Background);
        using var pill = new GraphicsPath();
        pill.AddArc(0, 0, 46, 46, 90, 180); pill.AddArc(372, 0, 46, 46, 270, 180); pill.CloseFigure();
        g.FillPath(surface, pill); g.DrawPath(border, pill);
        using var ink = new Pen(palette.Foreground, 1.6f) { LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(palette.Foreground);
        g.DrawPolygon(ink, new Point[] {new Point(20, 20), new Point(25, 20), new Point(31, 15), new Point(31, 31), new Point(25, 26), new Point(20, 26) });
        g.DrawArc(ink, 30, 16, 12, 14, -60, 120);
        using var captionFont = new Font("Segoe UI", 9.5f);
        g.DrawString("Paused", captionFont, fill, new PointF(55, 14));
        DrawSkip(g, ink, fill, 188, false); DrawSkip(g, ink, fill, 224, true);
        g.DrawString("1×", captionFont, fill, new PointF(262, 14));
        g.FillPolygon(fill, new Point[] {new Point(317, 16), new Point(327, 23), new Point(317, 30) });
        g.FillRectangle(fill, 354, 19, 9, 9);
        g.DrawLines(ink, new Point[] {new Point(390, 25), new Point(395, 20), new Point(400, 25) });
        g.Restore(state);
    }

    private static void DrawSkip(Graphics g, Pen pen, Brush fill, int centre, bool next)
    {
        var direction = next ? 1 : -1;
        g.FillPolygon(fill, new Point[] {new Point(centre - direction * 5, 17), new Point(centre + direction * 3, 23), new Point(centre - direction * 5, 29) });
        g.DrawLine(pen, centre + direction * 6, 17, centre + direction * 6, 29);
    }
}
