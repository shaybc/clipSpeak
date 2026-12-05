// Applies application colors to standard dialog controls and native window captions.
namespace ClipSpeak;

internal static class WindowTheme
{
    /// <summary>Applies a theme to a dialog without changing its content, layout, or highlight preference.</summary>
    public static void Apply(Form form, AppTheme theme)
    {
        ApplyControl(form, theme);
        form.Tag = theme;
        form.HandleCreated -= UpdateCaption;
        form.HandleCreated += UpdateCaption;
        if (form.IsHandleCreated) UpdateCaption(form, EventArgs.Empty);
        form.Invalidate(true);
    }

    private static void ApplyControl(Control control, AppTheme theme)
    {
        if (control.Name == "HighlightColorPreview") return;
        if (control is ReadAloudTextBox reading) { reading.ApplyTheme(theme); return; }
        if (control is DictationPreviewBox preview) { preview.ApplyTheme(theme); return; }
        var palette = AppThemePalette.For(theme);
        var muted = control.ForeColor == SystemColors.GrayText
            || control.ForeColor == AppThemePalette.For(AppTheme.Dark).Muted || control.ForeColor == AppThemePalette.For(AppTheme.Light).Muted;
        control.BackColor = control is TextBoxBase or ComboBox or Button ? palette.Surface : palette.Background;
        control.ForeColor = muted ? palette.Muted : palette.Foreground;
        if (control is Button button)
        {
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = palette.Border;
        }
        if (control is ComboBox combo) combo.FlatStyle = FlatStyle.Flat;
        if (control is CheckBox check) check.UseVisualStyleBackColor = false;
        if (control is LinkLabel link)
        {
            link.LinkColor = palette.Link;
            link.ActiveLinkColor = palette.Link;
            link.VisitedLinkColor = palette.Link;
        }
        if (control.ContextMenuStrip is { } menu) MenuStyling.ApplyTheme(menu, theme);
        foreach (Control child in control.Controls) ApplyControl(child, theme);
    }

    private static void UpdateCaption(object? sender, EventArgs e)
    {
        if (sender is not Form { Tag: AppTheme theme } form) return;
        var palette = AppThemePalette.For(theme);
        var darkMode = theme == AppTheme.Light ? 0 : 1;
        DwmSetWindowAttribute(form.Handle, 20, ref darkMode, sizeof(int));
        var background = ColorTranslator.ToWin32(palette.Background);
        DwmSetWindowAttribute(form.Handle, 35, ref background, sizeof(int));
        var foreground = ColorTranslator.ToWin32(palette.Foreground);
        DwmSetWindowAttribute(form.Handle, 36, ref foreground, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
