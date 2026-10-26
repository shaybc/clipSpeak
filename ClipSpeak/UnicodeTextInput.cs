// Inserts literal text without replacing the clipboard or generating shortcut commands.
using System.Runtime.InteropServices;

namespace ClipSpeak;

/// <summary>Creates correctly sized Win32 INPUT packets for Unicode text.</summary>
internal static class UnicodeTextInput
{
    /// <summary>Returns true only when Windows accepted every character event.</summary>
    public static bool TrySend(string text)
    {
        var inputs = new Input[text.Length * 2];
        for (var i = 0; i < text.Length; i++)
        {
            var character = char.IsControl(text[i]) ? ' ' : text[i];
            inputs[2 * i] = new Input { Type = 1, Data = new InputUnion { Keyboard = new Keyboard { Scan = character, Flags = 4 } } };
            inputs[2 * i + 1] = inputs[2 * i];
            inputs[2 * i + 1].Data.Keyboard.Flags |= 2;
        }
        return inputs.Length == 0 || SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) == inputs.Length;
    }

    /// <summary>Checks physical modifiers so dictation never turns into a Ctrl/Alt/Win shortcut.</summary>
    public static bool ModifiersPressed() => new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(key => (GetAsyncKeyState(key) & 0x8000) != 0);

    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type; public InputUnion Data; }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion
    {
        [FieldOffset(0)] public Keyboard Keyboard;
        [FieldOffset(0)] public Mouse Mouse;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Keyboard { public ushort Key, Scan; public uint Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct Mouse { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
}
