namespace ClipSpeak;

internal static class KeyboardInput
{
    private const ushort VkControl = 0x11;
    private const ushort VkShift = 0x10;
    private const ushort VkMenu = 0x12;
    private const ushort VkLWin = 0x5B;
    private const ushort VkRWin = 0x5C;
    private const ushort VkC = 0x43;
    private const ushort VkR = 0x52;
    private const short KeyPressed = unchecked((short)0x8000);
    private const uint InputKeyboard = 1;
    private const uint KeyEventFKeyUp = 0x0002;

    public static void SendCopyShortcut()
    {
        WaitForPhysicalKeysReleased(VkControl, VkShift, VkMenu, VkLWin, VkRWin, VkR, VkC);
        Thread.Sleep(35);

        SendKeyboardInputs(
            KeyDown(VkControl),
            KeyDown(VkC),
            KeyUp(VkC),
            KeyUp(VkControl));
    }

    public static void SendCopyShortcutWithSendKeys()
    {
        WaitForPhysicalKeysReleased(VkControl, VkShift, VkMenu, VkLWin, VkRWin, VkR, VkC);
        Thread.Sleep(35);
        SendKeys.SendWait("^c");
    }

    public static void WaitForPhysicalKeysReleased(params ushort[] virtualKeys)
    {
        var deadline = Environment.TickCount64 + 800;
        while (Environment.TickCount64 < deadline && virtualKeys.Any(IsKeyPressed))
        {
            Thread.Sleep(25);
            Application.DoEvents();
        }
    }

    private static bool IsKeyPressed(ushort virtualKey)
    {
        return (GetAsyncKeyState(virtualKey) & KeyPressed) == KeyPressed;
    }

    private static void SendKeyboardInputs(params Input[] inputs)
    {
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) != inputs.Length)
            throw new ExternalException("Windows could not send the copy shortcut.");
    }

    private static Input KeyDown(ushort virtualKey) => new()
    {
        Type = InputKeyboard,
        Data = new InputUnion
        {
            Keyboard = new KeyboardInputData
            {
                VirtualKey = virtualKey
            }
        }
    };

    private static Input KeyUp(ushort virtualKey)
    {
        var input = KeyDown(virtualKey);
        input.Data.Keyboard.Flags = KeyEventFKeyUp;
        return input;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint inputCount, Input[] inputs, int inputSize);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        // INPUT's union must include MOUSEINPUT even when sending only keyboard events.
        // Otherwise cbSize is too small on x64 and Windows rejects the fallback copy.
        [FieldOffset(0)]
        public MouseInputData Mouse;

        [FieldOffset(0)]
        public KeyboardInputData Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInputData
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInputData
    {
        public ushort VirtualKey;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }
}
