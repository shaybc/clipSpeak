// Defines the shared colors used by the application's light and dark surfaces.
namespace ClipSpeak;

/// <summary>A consistent set of surface, text, border, and status colors for an application theme.</summary>
internal sealed record AppThemePalette(Color Background, Color Foreground, Color Surface, Color Border,
    Color Muted, Color Draft, Color Success, Color Warning, Color Link)
{
    private static readonly AppThemePalette Dark = new(
        Color.FromArgb(46, 46, 46), Color.FromArgb(235, 235, 235), Color.FromArgb(60, 60, 60), Color.FromArgb(80, 80, 80),
        Color.FromArgb(150, 150, 150), Color.FromArgb(160, 180, 195), Color.FromArgb(151, 220, 177), Color.FromArgb(240, 184, 125), Color.FromArgb(42, 166, 255));
    private static readonly AppThemePalette Light = new(
        Color.FromArgb(245, 245, 245), Color.FromArgb(30, 30, 30), Color.White, Color.FromArgb(185, 185, 185),
        Color.FromArgb(95, 95, 95), Color.FromArgb(70, 100, 125), Color.FromArgb(25, 125, 65), Color.FromArgb(145, 80, 15), Color.FromArgb(0, 95, 170));

    /// <summary>Returns the theme palette, falling back to Dark for unknown stored values.</summary>
    public static AppThemePalette For(AppTheme theme) => theme == AppTheme.Light ? Light : Dark;
}
