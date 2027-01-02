// Measures recording duration and displays it beside dictation status and controls.
using System.Diagnostics;

namespace ClipSpeak;

internal sealed partial class DictationPillForm
{
    private readonly Stopwatch _dictationTimer = new();
    private bool HasDictationTimer => State is DictationPillState.Listening or DictationPillState.Transcribing
        || _dictationTimer.ElapsedTicks > 0 && State is (DictationPillState.Copying or DictationPillState.Ready or DictationPillState.Inserted or DictationPillState.Empty or DictationPillState.Error);
    private Rectangle DictationTimerBounds => new(ClientSize.Width - Pixels(HasDictationLanguageIndicator ? 204 : CanDismissPreview ? 98 : 62), Pixels(7), Pixels(52), Pixels(32));

    private string DictationTimerCaption
    {
        get
        {
            var elapsed = _dictationTimer.Elapsed;
            return $"{(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}";
        }
    }

    private void UpdateDictationTimer(DictationPillState state)
    {
        if (state is DictationPillState.Starting or DictationPillState.Idle) _dictationTimer.Reset();
        else if (state == DictationPillState.Listening)
        {
            if (State != DictationPillState.Listening) _dictationTimer.Restart();
        }
        else _dictationTimer.Stop();
    }

    private void DrawDictationTimer(Graphics graphics)
    {
        TextRenderer.DrawText(graphics, DictationTimerCaption, _labelFont, DictationTimerBounds, _palette.Foreground,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
