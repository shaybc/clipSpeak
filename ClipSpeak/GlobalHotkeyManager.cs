using System.Runtime.InteropServices;

namespace ClipSpeak;

internal sealed class GlobalHotkeyManager : NativeWindow, IDisposable
{
    private const int WmHotkey = 0x0312;
    private int _nextId = 1;
    private bool _disposed;
    private readonly Dictionary<int, Action> _actions = [];

    public GlobalHotkeyManager()
    {
        CreateHandle(new CreateParams());
    }

    public bool Register(HotkeyDefinition hotkey, Action action, out string? error)
    {
        return Register(hotkey, action, false, out error);
    }

    /// <summary>Registers an action, optionally suppressing held-key repetition.</summary>
    public bool Register(HotkeyDefinition hotkey, Action action, bool noRepeat, out string? error)
    {
        error = null;
        if (!hotkey.IsValid)
        {
            error = "Choose at least one modifier and a key.";
            return false;
        }

        var id = _nextId++;
        if (!RegisterHotKey(Handle, id, (uint)hotkey.Modifiers | (noRepeat ? 0x4000u : 0u), (uint)hotkey.Key))
        {
            SelectionReadDiagnostics.Record("hotkey.registration.failed", $"id={id} action={action.Method.Name} win32Error={Marshal.GetLastWin32Error()}");
            error = $"Could not register {hotkey}. Another app may already use it.";
            return false;
        }

        _actions[id] = action;
        SelectionReadDiagnostics.Record("hotkey.registered", $"id={id} action={action.Method.Name}");
        return true;
    }

    public void Clear()
    {
        foreach (var id in _actions.Keys.ToArray())
        {
            UnregisterHotKey(Handle, id);
        }

        _actions.Clear();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && _actions.TryGetValue(m.WParam.ToInt32(), out var action))
        {
            try
            {
                SelectionReadDiagnostics.Record("hotkey.dispatch.begin", $"id={m.WParam} action={action.Method.Name}");
                action();
                SelectionReadDiagnostics.Record("hotkey.dispatch.end", $"id={m.WParam} action={action.Method.Name}");
            }
            catch (Exception ex)
            {
                SelectionReadDiagnostics.Record("hotkey.dispatch.failed", $"id={m.WParam} action={action.Method.Name}", ex);
                // Keep the tray app alive if a hotkey action fails unexpectedly.
            }

            return;
        }

        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Clear();
        DestroyHandle();
        _disposed = true;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
