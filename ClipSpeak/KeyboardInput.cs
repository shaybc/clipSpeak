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
    private const uint KeyEventFScanCode = 0x0008;
    private const ushort ScanControl = 0x1D;
    private const ushort ScanC = 0x2E;

    public static void SendCopyShortcut()
    {
        WaitForPhysicalKeysReleased(VkControl, VkShift, VkMenu, VkLWin, VkRWin, VkR, VkC);
        Thread.Sleep(35);

        SendKeyboardInputs(
            ScanKey(ScanControl),
            ScanKey(ScanC),
            ScanKey(ScanC, keyUp: true),
            ScanKey(ScanControl, keyUp: true));
    }

    public static void SendCopyShortcutWithSendKeys()
    {
        WaitForPhysicalKeysReleased(VkControl, VkShift, VkMenu, VkLWin, VkRWin, VkR, VkC);
        Thread.Sleep(35);
        SelectionReadDiagnostics.Write("input.sendKeys.begin");
        // Keep the retry independent of character translation, keyboard layout, and Caps Lock.
        SendKeyboardInputs(
            KeyDown(VkControl),
            KeyDown(VkC),
            KeyUp(VkC),
            KeyUp(VkControl));
        SelectionReadDiagnostics.Write("input.sendKeys.end");
    }

    public static void WaitForPhysicalKeysReleased(params ushort[] virtualKeys)
    {
        SelectionReadDiagnostics.Write("input.keyRelease.begin", $"pressedKeys={string.Join(",", virtualKeys.Where(IsKeyPressed))}");
        var deadline = Environment.TickCount64 + 800;
        while (Environment.TickCount64 < deadline && virtualKeys.Any(IsKeyPressed))
        {
            Thread.Sleep(25);
            Application.DoEvents();
        }
        SelectionReadDiagnostics.Write("input.keyRelease.end", $"pressedKeys={string.Join(",", virtualKeys.Where(IsKeyPressed))}");
    }

    private static bool IsKeyPressed(ushort virtualKey)
    {
        return (GetAsyncKeyState(virtualKey) & KeyPressed) == KeyPressed;
    }

    private static void SendKeyboardInputs(params Input[] inputs)
    {
        SelectionReadDiagnostics.Write("input.sendInput.begin", $"count={inputs.Length} inputSize={Marshal.SizeOf<Input>()}");
        var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        var error = Marshal.GetLastWin32Error();
        SelectionReadDiagnostics.Write("input.sendInput.end", $"sent={sent} expected={inputs.Length} win32Error={error}");
        if (sent != inputs.Length)
            throw new ExternalException("Windows could not send the copy shortcut.");
    }

    // Physical Ctrl+C avoids translating a character through the current keyboard layout.
    private static Input ScanKey(ushort scanCode, bool keyUp = false) => new()
    {
        Type = InputKeyboard,
        Data = new InputUnion
        {
            Keyboard = new KeyboardInputData
            {
                Scan = scanCode,
                Flags = KeyEventFScanCode | (keyUp ? KeyEventFKeyUp : 0u)
            }
        }
    };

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
