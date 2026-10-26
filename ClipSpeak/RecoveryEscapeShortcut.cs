// Captures Escape only while a completed recovery transcript can be dismissed.
using System.Runtime.InteropServices;

namespace ClipSpeak;

/// <summary>Temporarily registers an unmodified Escape shortcut without activating the pill.</summary>
internal sealed class RecoveryEscapeShortcut : NativeWindow, IDisposable
{
    private readonly Action _dismiss;
    private bool _disposed;

    /// <summary>Gets whether Escape is currently reserved for recovery dismissal.</summary>
    public bool IsRegistered { get; private set; }

    /// <summary>Creates a hidden message window for the recovery-only shortcut.</summary>
    public RecoveryEscapeShortcut(Action dismiss)
    {
        _dismiss = dismiss;
        CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
    }

    /// <summary>Reserves plain Escape during recovery and releases it everywhere else.</summary>
    public void SetEnabled(bool enabled)
    {
        if (_disposed || enabled == IsRegistered) return;
        if (enabled) IsRegistered = RegisterHotKey(Handle, 1, 0x4000, (uint)Keys.Escape); // MOD_NOREPEAT
        else
        {
            UnregisterHotKey(Handle, 1);
            IsRegistered = false;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0312 && message.WParam.ToInt32() == 1 && IsRegistered) // WM_HOTKEY
        {
            _dismiss();
            return;
        }
        base.WndProc(ref message);
    }

    /// <summary>Releases Escape and the message window when the pill closes.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        SetEnabled(false);
        DestroyHandle();
        _disposed = true;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
}
