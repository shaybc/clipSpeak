// Identifies the application and field chosen when dictation starts.
using System.Runtime.InteropServices;

namespace ClipSpeak;

/// <summary>An insertion destination; handles and process identity must still match before typing.</summary>
internal sealed record FocusedTextTarget(IntPtr Window, IntPtr Control, uint ProcessId)
{
    /// <summary>Reads the current focused field without activating or changing any window.</summary>
    public static FocusedTextTarget? Capture()
    {
        var window = ForegroundWindow.Current;
        if (window == IntPtr.Zero) return null;
        var thread = GetWindowThreadProcessId(window, out var process);
        var info = new GuiThreadInfo { Size = (uint)Marshal.SizeOf<GuiThreadInfo>() };
        if (thread == 0 || !GetGUIThreadInfo(thread, ref info) || info.Focus == IntPtr.Zero) return null;
        return new FocusedTextTarget(window, info.Focus, process);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public uint Size, Flags;
        public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int Left, Top, Right, Bottom;
    }
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
}
