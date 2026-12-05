// Keeps the settings workspace's colors and navigation styling local to settings.
using System.Drawing.Drawing2D;

namespace ClipSpeak;

internal static class SettingsScreenStyle
{
    internal static readonly Color Accent = Color.FromArgb(0, 139, 245);
    internal static Color Background(AppTheme theme) => theme == AppTheme.Light ? Color.FromArgb(245, 247, 250) : Color.FromArgb(29, 32, 35);
    internal static Color Surface(AppTheme theme) => theme == AppTheme.Light ? Color.White : Color.FromArgb(35, 39, 43);
    internal static Color Border(AppTheme theme) => theme == AppTheme.Light ? Color.FromArgb(215, 222, 230) : Color.FromArgb(67, 73, 79);

    /// <summary>Applies the settings palette without changing other application surfaces.</summary>
    public static void Apply(Control control, AppTheme theme)
    {
        if (control is SettingsAppearancePreview || control.Name == "HighlightColorPreview") return;
        var palette = AppThemePalette.For(theme);
        var muted = control.ForeColor == SystemColors.GrayText || control.ForeColor == palette.Muted;
        var inCard = control is SettingsCard || HasCardParent(control);
        control.BackColor = inCard ? Surface(theme) : Background(theme);
        control.ForeColor = muted ? palette.Muted : palette.Foreground;
        if (control.Name == "SettingsNavigation" || HasNavigationParent(control))
            control.BackColor = theme == AppTheme.Light ? Color.FromArgb(237, 241, 246) : Color.FromArgb(21, 24, 27);
        if (control is SettingsCard card) { card.BorderColor = Border(theme); card.Invalidate(); }
        if (control is Button button)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Border(theme);
            button.FlatAppearance.MouseOverBackColor = theme == AppTheme.Light ? Color.FromArgb(223, 234, 246) : Color.FromArgb(48, 58, 69);
            button.UseVisualStyleBackColor = false;
            button.BackColor = Surface(theme);
            if (button.Name == "SaveSettingsButton") { button.BackColor = Accent; button.ForeColor = Color.White; button.FlatAppearance.BorderSize = 0; }
        }
        if (control is TextBoxBase or ComboBox) control.BackColor = theme == AppTheme.Light ? Color.White : Color.FromArgb(28, 32, 36);
        foreach (Control child in control.Controls) Apply(child, theme);
    }

    private static bool HasCardParent(Control control)
    {
        for (var parent = control.Parent; parent is not null; parent = parent.Parent)
            if (parent is SettingsCard) return true;
        return false;
    }

    private static bool HasNavigationParent(Control control)
    {
        for (var parent = control.Parent; parent is not null; parent = parent.Parent)
            if (parent.Name == "SettingsNavigation") return true;
        return false;
    }
}

/// <summary>A bordered section grouping related settings.</summary>
internal sealed class SettingsCard : Panel
{
    public Color BorderColor { get; set; }
    public SettingsCard() => DoubleBuffered = true;
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawRoundedRectangle(pen, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 10);
    }
}

/// <summary>A subject navigation button with a compact line icon.</summary>
internal sealed class SettingsNavigationButton(int icon) : Button
{
    private bool _selected;
    public void SetSelected(bool selected, AppTheme theme)
    {
        _selected = selected;
        BackColor = selected ? Color.FromArgb(23, 83, 139) : theme == AppTheme.Light ? Color.FromArgb(237, 241, 246) : Color.FromArgb(21, 24, 27);
        ForeColor = selected ? Color.White : AppThemePalette.For(theme).Foreground;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var x = 18f; var y = Height / 2f;
        using var pen = new Pen(ForeColor, 1.7f) { LineJoin = LineJoin.Round };
        if (_selected) { using var accent = new SolidBrush(SettingsScreenStyle.Accent); e.Graphics.FillRectangle(accent, 0, 8, 3, Height - 16); }
        switch (icon)
        {
            case 0: e.Graphics.DrawPolygon(pen, [new PointF(x + 2, y - 8), new PointF(x + 2, y + 8), new PointF(x + 15, y)]); break;
            case 1:
                e.Graphics.DrawRoundedRectangle(pen, new RectangleF(x + 5, y - 10, 8, 14), 4);
                e.Graphics.DrawArc(pen, x + 1, y - 8, 16, 18, 0, 180);
                e.Graphics.DrawLine(pen, x + 9, y + 10, x + 9, y + 14); break;
            case 2:
                e.Graphics.DrawRectangle(pen, x, y - 8, 20, 14); e.Graphics.DrawLine(pen, x + 10, y + 6, x + 10, y + 11);
                e.Graphics.DrawLine(pen, x + 4, y + 11, x + 16, y + 11); break;
            case 3:
                e.Graphics.DrawRectangle(pen, x, y - 7, 22, 15);
                for (var i = 0; i < 4; i++) e.Graphics.DrawLine(pen, x + 4 + i * 4, y - 3, x + 4 + i * 4, y);
                e.Graphics.DrawLine(pen, x + 5, y + 4, x + 17, y + 4); break;
            default:
                e.Graphics.DrawLines(pen, [new PointF(x, y), new PointF(x + 5, y), new PointF(x + 8, y - 9), new PointF(x + 13, y + 9), new PointF(x + 16, y), new PointF(x + 23, y)]); break;
        }
    }
}

/// <summary>A theme selector with a miniature window preview.</summary>
internal sealed class SettingsThemeChoice(AppTheme theme) : Button
{
    private bool _selected;
    public void SetSelected(AppTheme selected) { _selected = selected == theme; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var background = new SolidBrush(theme == AppTheme.Light ? Color.FromArgb(243, 245, 248) : Color.FromArgb(28, 31, 35));
        using var line = new Pen(theme == AppTheme.Light ? Color.FromArgb(180, 190, 202) : Color.FromArgb(94, 102, 113), 3);
        var bounds = new Rectangle(12, 10, Math.Max(10, Width - 24), 34);
        g.FillRectangle(background, bounds);
        g.DrawLine(line, 20, 22, Width - 20, 22); g.DrawLine(line, 20, 32, Width - 36, 32);
        TextRenderer.DrawText(g, (_selected ? "● " : "○ ") + theme, Font, new Rectangle(8, 48, Width - 16, 26), ForeColor, TextFormatFlags.HorizontalCenter);
        if (_selected) { using var pen = new Pen(SettingsScreenStyle.Accent, 2); g.DrawRectangle(pen, 1, 1, Width - 3, Height - 3); }
    }
}

internal static class SettingsDrawing
{
    /// <summary>Draws a rounded section border using a disposable drawing path.</summary>
    public static void DrawRoundedRectangle(this Graphics graphics, Pen pen, RectangleF rectangle, float radius)
    {
        using var path = new GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(rectangle.Left, rectangle.Top, diameter, diameter, 180, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Top, diameter, diameter, 270, 90);
        path.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rectangle.Left, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        graphics.DrawPath(pen, path);
    }
}

/// <summary>A selectable dictation destination with a short explanation.</summary>
internal sealed class SettingsDeliveryChoice(string title, string description) : Button
{
    private bool _selected;
    private AppTheme _theme;
    public void SetSelected(bool selected, AppTheme theme)
    {
        _selected = selected;
        _theme = theme;
        BackColor = selected ? theme == AppTheme.Light ? Color.FromArgb(229, 241, 255) : Color.FromArgb(27, 49, 68) : SettingsScreenStyle.Surface(theme);
        FlatAppearance.BorderColor = selected ? SettingsScreenStyle.Accent : SettingsScreenStyle.Border(theme);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var scale = DeviceDpi / 96f;
        int S(int value) => (int)Math.Round(value * scale);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(_selected ? SettingsScreenStyle.Accent : ForeColor, 2 * scale);
        e.Graphics.DrawEllipse(pen, S(14), S(17), S(16), S(16));
        if (_selected) { using var fill = new SolidBrush(SettingsScreenStyle.Accent); e.Graphics.FillEllipse(fill, S(18), S(21), S(8), S(8)); }
        using var heading = new Font("Segoe UI", 10, FontStyle.Bold);
        TextRenderer.DrawText(e.Graphics, title, heading, new Rectangle(S(42), S(13), Width - S(52), S(24)), ForeColor,
            TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(e.Graphics, description, Font, new Rectangle(S(42), S(39), Width - S(52), Height - S(40)), AppThemePalette.For(_theme).Muted,
            TextFormatFlags.Left | TextFormatFlags.WordBreak);
    }
}
