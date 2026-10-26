// Delivers finalized dictation only to the application/field selected at session start.
namespace ClipSpeak;

/// <summary>Stops automatic insertion after focus changes or Windows rejects input.</summary>
internal sealed class FocusedTextWriter : IDisposable
{
    private readonly FocusedTextTarget _target;
    private readonly Func<FocusedTextTarget?> _current;
    private readonly Func<string, bool> _send;
    private readonly Func<bool> _modifiers;
    private readonly System.Windows.Forms.Timer _focusMonitor = new() { Interval = 100 };
    private bool _hasWritten;

    /// <summary>Gets why automatic insertion paused, or null while insertion is available.</summary>
    public string? Error { get; private set; }

    /// <summary>Reports the first delivery pause on the UI thread.</summary>
    public event Action<string>? Paused;

    private void Pause(string message)
    {
        if (Error is not null) return;
        Error = message;
        Paused?.Invoke(message);
    }

    /// <summary>Captures the focused external field without changing the foreground window.</summary>
    public static FocusedTextWriter Capture()
    {
        var target = FocusedTextTarget.Capture();
        if (target is null || target.ProcessId == Environment.ProcessId)
            throw new InvalidOperationException("Click the target application's text field before starting dictation.");
        return new FocusedTextWriter(target, FocusedTextTarget.Capture, UnicodeTextInput.TrySend, UnicodeTextInput.ModifiersPressed);
    }

    /// <summary>Creates a delivery session; delegates also allow isolated editor/focus tests.</summary>
    internal FocusedTextWriter(FocusedTextTarget target, Func<FocusedTextTarget?> current, Func<string, bool> send, Func<bool> modifiers)
    {
        _target = target;
        _current = current;
        _send = send;
        _modifiers = modifiers;
        _focusMonitor.Tick += (_, _) => CheckFocus();
        _focusMonitor.Start();
    }

    private bool CheckFocus()
    {
        if (Error is not null) return false;
        if (_current() == _target) return true;
        Pause("Typing paused because the focused application or field changed. Copy the transcript from the pill if needed.");
        return false;
    }

    /// <summary>Types one finalized chunk, with spacing; never retries partially accepted input.</summary>
    public async Task<bool> TryWriteChunkAsync(string text, CancellationToken token)
    {
        if (!CheckFocus()) return false;
        var deadline = Environment.TickCount64 + 2000;
        while (_modifiers())
        {
            if (!CheckFocus()) return false;
            if (Environment.TickCount64 >= deadline)
            {
                Pause("Typing paused because a modifier key stayed pressed. Copy the transcript from the pill if needed.");
                return false;
            }
            await Task.Delay(25, token);
        }
        var value = (_hasWritten ? " " : "") + text.Trim();
        for (var offset = 0; offset < value.Length;)
        {
            token.ThrowIfCancellationRequested();
            if (!CheckFocus()) return false;
            if (_modifiers())
            {
                Pause("Typing paused because a modifier key was pressed during insertion. Copy the transcript from the pill if needed.");
                return false;
            }
            var count = Math.Min(32, value.Length - offset);
            if (offset + count < value.Length && char.IsHighSurrogate(value[offset + count - 1])) count++;
            if (!_send(value.Substring(offset, count)))
            {
                Pause("Windows blocked or partially accepted typing. Some text may already be inserted; no automatic retry was made. Use the pill transcript to recover it.");
                return false;
            }
            offset += count;
        }
        _hasWritten = true;
        return true;
    }

    /// <summary>Stops monitoring focus when the dictation session ends.</summary>
    public void Dispose() => _focusMonitor.Dispose();
}
