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
            SelectionReadDiagnostics.Write("focus.activate.begin", $"target=0x{targetWindow.ToInt64():X}");
            ForegroundWindow.TryActivate(targetWindow);
            SelectionReadDiagnostics.Write("focus.activate.end", $"foreground=0x{ForegroundWindow.Current.ToInt64():X}");
            if (ForegroundWindow.Current != targetWindow)
            {
                SelectionReadDiagnostics.Write("focus.activate.failed");
                return null;
            }

            SelectionReadDiagnostics.Write("clipboard.backup.begin");
            using var previousClipboard = SelectionClipboardSnapshot.TryCapture();
            SelectionReadDiagnostics.Write("clipboard.backup.end", $"success={previousClipboard is not null}");
            if (previousClipboard is null) return null;
            try
            {
                // Use native input first so initial capture does not depend on SendKeys' synchronous wait.
                var text = TryCopySelectionToClipboard(KeyboardInput.SendCopyShortcut, targetWindow);
                if (text is not null)
                {
                    return text;
                }

                return TryCopySelectionToClipboard(KeyboardInput.SendCopyShortcutWithSendKeys, targetWindow);
            }
            finally
            {
                SelectionReadDiagnostics.Write("clipboard.restore.begin");
                if (!previousClipboard.TryRestore())
                    throw new ExternalException("The previous clipboard contents could not be restored.");
                SelectionReadDiagnostics.Write("clipboard.restore.end");
            }
        }
        catch (Exception ex) when (ex is ExternalException or ThreadStateException or COMException)
        {
            SelectionReadDiagnostics.Write("capture.failed", error: ex);
            return null;
        }
    }

    private static string? TryCopySelectionToClipboard(Action copySelection, IntPtr targetWindow)
    {
        SelectionReadDiagnostics.Write("copy.attempt.begin", $"method={copySelection.Method.Name}");
        if (ForegroundWindow.Current != targetWindow)
        {
            SelectionReadDiagnostics.Write("copy.focusChanged.beforeSend", $"foreground=0x{ForegroundWindow.Current.ToInt64():X}");
            return null;
        }
        var clipboardSequence = GetClipboardSequenceNumber();
        try
        {
            copySelection();
            SelectionReadDiagnostics.Write("copy.send.returned", $"method={copySelection.Method.Name} sequenceBefore={clipboardSequence}");
        }
        catch (Exception ex) when (ex is ExternalException or ThreadStateException or COMException)
        {
            SelectionReadDiagnostics.Write("copy.send.failed", $"method={copySelection.Method.Name}", ex);
            return null;
        }

        var deadline = Environment.TickCount64 + ClipboardCopyTimeoutMilliseconds;
        var lastSequence = clipboardSequence;
        var readErrorLogged = false;
        while (Environment.TickCount64 < deadline)
        {
            Application.DoEvents();
            if (ForegroundWindow.Current != targetWindow)
            {
                SelectionReadDiagnostics.Write("copy.focusChanged.waiting", $"foreground=0x{ForegroundWindow.Current.ToInt64():X}");
                return null;
            }

            try
            {
                var sequence = GetClipboardSequenceNumber();
                if (sequence != lastSequence)
                {
                    SelectionReadDiagnostics.Write("clipboard.sequence.changed", $"before={lastSequence} after={sequence}");
                    lastSequence = sequence;
                }
                if (sequence != clipboardSequence && Clipboard.ContainsText(TextDataFormat.UnicodeText))
                {
                    var text = Clipboard.GetText(TextDataFormat.UnicodeText);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        SelectionReadDiagnostics.Write("copy.text.captured", $"characters={text.Length}");
                        return text;
                    }
                }
            }
            catch (Exception ex) when (ex is ExternalException or ThreadStateException or COMException)
            {
                if (!readErrorLogged)
                {
                    SelectionReadDiagnostics.Write("clipboard.read.retry", error: ex);
                    readErrorLogged = true;
                }
                // Delayed rendering or another clipboard user can fail briefly after Copy.
                // Keep waiting for this copy instead of requiring another user hotkey press.
            }

            Thread.Sleep(25);
        }

        SelectionReadDiagnostics.Write("copy.timeout", $"method={copySelection.Method.Name} sequenceBefore={clipboardSequence} sequenceAfter={GetClipboardSequenceNumber()}");
        return null;
    }

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();
}
