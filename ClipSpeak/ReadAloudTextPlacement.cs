// Keeps the optional attached text window directly below its pill within the active screen.
namespace ClipSpeak;

internal static class ReadAloudTextPlacement
{
    /// <summary>Moves the pill with its text window, then applies the existing group alignment and screen limits.</summary>
    public static void PositionPillAboveText(DictationPillForm pill, ReadAloudTextForm window)
    {
        var gap = (int)Math.Round(8 * pill.DeviceDpi / 96.0);
        pill.Location = new Point(window.Left, window.Top - pill.Height - gap);
        PositionBelowPill(pill, window);
    }

    /// <summary>Aligns the windows' left edges and keeps the pair visible, resizing oversized text windows if needed.</summary>
    public static void PositionBelowPill(DictationPillForm pill, ReadAloudTextForm window)
    {
        var area = Screen.FromRectangle(pill.Bounds).WorkingArea;
        var gap = (int)Math.Round(8 * pill.DeviceDpi / 96.0);
        window.Size = new Size(
            Math.Max(window.MinimumSize.Width, Math.Min(window.Width, area.Width)),
            Math.Max(window.MinimumSize.Height, Math.Min(window.Height, area.Height - pill.Height - gap)));
        var groupWidth = Math.Max(pill.Width, window.Width);
        var groupHeight = pill.Height + gap + window.Height;
        var location = new Point(
            Math.Clamp(pill.Left, area.Left, Math.Max(area.Left, area.Right - groupWidth)),
            Math.Clamp(pill.Top, area.Top, Math.Max(area.Top, area.Bottom - groupHeight)));
        pill.Location = location;
        // Profile switches should retain screen-edge corrections; user drags still use the existing save handler.
        pill.SavedPosition = location;
        window.Location = new Point(location.X, location.Y + pill.Height + gap);
    }
}
