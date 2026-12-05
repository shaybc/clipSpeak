// Captures a selection using temporary clipboard copies while preserving existing formats.
namespace ClipSpeak;

internal sealed class SelectedTextReader
{
    private const int ClipboardCopyTimeoutMilliseconds = 1500;

    public string? TryGetSelectedText(IntPtr targetWindow = default)
    {
        try
        {
            if (targetWindow == IntPtr.Zero) targetWindow = ForegroundWindow.Current;
            ForegroundWindow.TryActivate(targetWindow);
            if (ForegroundWindow.Current != targetWindow) return null;

            using var previousClipboard = SelectionClipboardSnapshot.TryCapture();
            if (previousClipboard is null) return null;
            try
            {
                var text = TryCopySelectionToClipboard(KeyboardInput.SendCopyShortcutWithSendKeys, targetWindow);
                if (text is not null)
                {
                    return text;
                }

                return TryCopySelectionToClipboard(KeyboardInput.SendCopyShortcut, targetWindow);
            }
            finally
            {
                if (!previousClipboard.TryRestore())
                    throw new ExternalException("The previous clipboard contents could not be restored.");
            }
        }
        catch (Exception ex) when (ex is ExternalException or ThreadStateException or COMException)
        {
            return null;
        }
    }

    private static string? TryCopySelectionToClipboard(Action copySelection, IntPtr targetWindow)
    {
        if (ForegroundWindow.Current != targetWindow) return null;
        var clipboardSequence = GetClipboardSequenceNumber();
        try
        {
            copySelection();
        }
        catch (Exception ex) when (ex is ExternalException or ThreadStateException or COMException)
        {
            return null;
        }

        var deadline = Environment.TickCount64 + ClipboardCopyTimeoutMilliseconds;
        while (Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            if (ForegroundWindow.Current != targetWindow) return null;

            try
            {
                if (GetClipboardSequenceNumber() != clipboardSequence && Clipboard.ContainsText(TextDataFormat.UnicodeText))
                {
                    var text = Clipboard.GetText(TextDataFormat.UnicodeText);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        return text;
                    }
                }
            }
            catch (Exception ex) when (ex is ExternalException or ThreadStateException or COMException)
            {
                // Delayed rendering or another clipboard user can fail briefly after Copy.
                // Keep waiting for this copy instead of requiring another user hotkey press.
            }

            Thread.Sleep(25);
        }

        return null;
    }

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();
}
