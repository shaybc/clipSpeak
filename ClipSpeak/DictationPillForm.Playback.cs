// Draws the read-aloud profile using the shared non-activating pill shell.
using System.Drawing.Drawing2D;
using System.Globalization;

namespace ClipSpeak;

internal sealed partial class DictationPillForm
{
    private ContextMenuStrip? _playbackSpeedMenu;
    private double _playbackSpeed = 1;
    private bool _readAloudTextVisible;
    private bool IsPlayback => State is DictationPillState.ReadingAloud or DictationPillState.PlaybackPaused;
    private Rectangle PlaybackSpeedBounds => new(ClientSize.Width - Pixels(174), Pixels(7), Pixels(58), Pixels(32));

    private Rectangle PlaybackToggleBounds => new(ClientSize.Width - Pixels(112), Pixels(7), Pixels(32), Pixels(32));

    private Rectangle PlaybackStopBounds => new(ClientSize.Width - Pixels(76), Pixels(7), Pixels(32), Pixels(32));
    private Rectangle PlaybackTextBounds => StopBounds;
    private Rectangle PlaybackPreviousBounds => new(ClientSize.Width - Pixels(246), Pixels(7), Pixels(32), Pixels(32));
    private Rectangle PlaybackNextBounds => new(ClientSize.Width - Pixels(210), Pixels(7), Pixels(32), Pixels(32));

    /// <summary>Requests a restart or previous sentence.</summary>
    public event Action? PlaybackPreviousRequested;
    /// <summary>Requests the next sentence.</summary>
    public event Action? PlaybackNextRequested;

    /// <summary>Requests the read-aloud text window to be shown or hidden.</summary>
    public event Action? PlaybackTextToggleRequested;

    /// <summary>Keeps the chevron direction synchronized with the actual text window visibility.</summary>
    public bool ReadAloudTextVisible
    {
        get => _readAloudTextVisible;
        set
        {
            if (_readAloudTextVisible == value) return;
            _readAloudTextVisible = value;
            Invalidate();
        }
    }

    /// <summary>Requests the current read-aloud session to stop.</summary>
    public event Action? PlaybackStopRequested;

    /// <summary>Requests pause or resume from the read-aloud profile.</summary>
    public event Action? PlaybackToggleRequested;

    /// <summary>Requests an approximate reading-speed multiplier from the speed menu.</summary>
    public event Action<double>? PlaybackSpeedRequested;

    /// <summary>Shows the read-aloud profile without activating the pill or discarding speech.</summary>
    public void ShowPlayback(bool paused, double speed)
    {
        _playbackSpeed = speed;
        AccessibleDescription = "Read aloud. Click back to restart the sentence, or twice quickly for the previous sentence. Click next to advance a sentence. Click play or pause to resume or pause reading. Click the square to stop reading; the pill remains visible when Keep floating pill visible when idle is enabled. Click the speed to change reading speed. Click the chevron to show or hide the reading text. Drag the pill to move it.";
        ShowStatus(paused ? DictationPillState.PlaybackPaused : DictationPillState.ReadingAloud);
    }

    private void DrawPlayback(Graphics graphics, int middle)
    {
        using var icon = new Pen(_palette.Foreground, Pixels(1.5)) { LineJoin = LineJoin.Round };
        graphics.DrawPolygon(icon, new Point[]
        {
            new(Pixels(21), middle - Pixels(3)), new(Pixels(26), middle - Pixels(3)),
            new(Pixels(32), middle - Pixels(8)), new(Pixels(32), middle + Pixels(8)),
            new(Pixels(26), middle + Pixels(3)), new(Pixels(21), middle + Pixels(3))
        });
        graphics.DrawArc(icon, Pixels(30), middle - Pixels(7), Pixels(12), Pixels(14), -60, 120);
        var centre = PlaybackToggleBounds.Left + PlaybackToggleBounds.Width / 2;
        using var brush = new SolidBrush(_palette.Foreground);
        if (State == DictationPillState.PlaybackPaused)
            graphics.FillPolygon(brush, new Point[] { new(centre - Pixels(4), middle - Pixels(7)), new(centre + Pixels(6), middle), new(centre - Pixels(4), middle + Pixels(7)) });
        else
        {
            graphics.FillRectangle(brush, centre - Pixels(5), middle - Pixels(6), Pixels(3), Pixels(12));
            graphics.FillRectangle(brush, centre + Pixels(2), middle - Pixels(6), Pixels(3), Pixels(12));
        }
        DrawSentenceButton(graphics, icon, brush, PlaybackPreviousBounds, middle, false);
        DrawSentenceButton(graphics, icon, brush, PlaybackNextBounds, middle, true);
        var stop = PlaybackStopBounds;
        graphics.FillRectangle(brush, stop.Left + (stop.Width - Pixels(9)) / 2, middle - Pixels(4.5), Pixels(9), Pixels(9));
        var chevronCentre = PlaybackTextBounds.Left + PlaybackTextBounds.Width / 2;
        var direction = ReadAloudTextVisible ? -1 : 1;
        graphics.DrawLines(icon, new Point[]
        {
            new(chevronCentre - Pixels(5), middle - direction * Pixels(2)),
            new(chevronCentre, middle + direction * Pixels(3)),
            new(chevronCentre + Pixels(5), middle - direction * Pixels(2))
        });
        TextRenderer.DrawText(graphics, Caption, _labelFont, new Rectangle(Pixels(55), 0, PlaybackPreviousBounds.Left - Pixels(59), Pixels(46)), _palette.Foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(graphics, _playbackSpeed.ToString("0.##", CultureInfo.InvariantCulture) + "×", _labelFont, PlaybackSpeedBounds, _palette.Foreground,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }

    private void DrawSentenceButton(Graphics graphics, Pen pen, Brush brush, Rectangle bounds, int middle, bool forward)
    {
        var centre = bounds.Left + bounds.Width / 2;
        var direction = forward ? 1 : -1;
        graphics.FillPolygon(brush, new Point[]
        {
            new(centre - direction * Pixels(5), middle - Pixels(6)),
            new(centre + direction * Pixels(3), middle),
            new(centre - direction * Pixels(5), middle + Pixels(6))
        });
        graphics.DrawLine(pen, centre + direction * Pixels(6), middle - Pixels(6), centre + direction * Pixels(6), middle + Pixels(6));
    }
    private void UpdatePlaybackCursor(Point location)
    {
        var previous = PlaybackPreviousBounds.Contains(location);
        var next = PlaybackNextBounds.Contains(location);
        var toggle = PlaybackToggleBounds.Contains(location);
        var stop = PlaybackStopBounds.Contains(location);
        var text = PlaybackTextBounds.Contains(location);
        var speed = PlaybackSpeedBounds.Contains(location);
        Cursor = previous || next || toggle || stop || speed || text ? Cursors.Hand : Cursors.SizeAll;
        _toolTip.SetToolTip(this, previous ? "Restart sentence (press twice quickly for previous)" : next ? "Next sentence" : text ? ReadAloudTextVisible ? "Hide reading text" : "Show reading text" : stop ? KeepVisibleWhenIdle ? "Stop reading" : "Stop reading and hide" : toggle ? State == DictationPillState.PlaybackPaused ? "Resume reading" : "Pause reading"
            : speed ? "Reading speed (approximate)" : "Drag to move");
    }

    private bool HandlePlaybackClick(Point location)
    {
        if (PlaybackPreviousBounds.Contains(location))
        {
            PlaybackPreviousRequested?.Invoke();
            return true;
        }
        if (PlaybackNextBounds.Contains(location))
        {
            PlaybackNextRequested?.Invoke();
            return true;
        }
        if (PlaybackTextBounds.Contains(location))
        {
            PlaybackTextToggleRequested?.Invoke();
            return true;
        }
        if (PlaybackStopBounds.Contains(location))
        {
            PlaybackStopRequested?.Invoke();
            return true;
        }
        if (PlaybackToggleBounds.Contains(location))
        {
            PlaybackToggleRequested?.Invoke();
            return true;
        }
        if (!PlaybackSpeedBounds.Contains(location)) return false;
        _playbackSpeedMenu?.Dispose();
        _playbackSpeedMenu = MenuStyling.CreateMenu();
        foreach (var speed in new[] { 0.5, 0.75, 1, 1.25, 1.5, 1.75, 2 })
        {
            var item = new ToolStripMenuItem(speed.ToString("0.##", CultureInfo.InvariantCulture) + "×" + (speed == 1 ? " (Normal)" : ""))
            {
                Checked = speed == _playbackSpeed
            };
            item.Click += (_, _) => PlaybackSpeedRequested?.Invoke(speed);
            _playbackSpeedMenu.Items.Add(item);
        }
        _playbackSpeedMenu.Show(this, new Point(PlaybackSpeedBounds.Left, PlaybackSpeedBounds.Bottom));
        return true;
    }
}
