// Publishes dictation text using the existing WinForms STA thread.
namespace ClipSpeak;

/// <summary>Retries temporary clipboard contention without blocking the UI message loop.</summary>
internal sealed class ClipboardWriter
{
    /// <summary>Copies Unicode text, returning false when the clipboard remains unavailable.</summary>
    public async Task<bool> TryWriteTextAsync(string text, CancellationToken token)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                Clipboard.SetText(text, TextDataFormat.UnicodeText);
                return true;
            }
            catch (Exception ex) when (ex is ExternalException or ThreadStateException)
            {
                if (attempt == 4) return false;
                await Task.Delay(100, token);
            }
        }
        return false;
    }
}
