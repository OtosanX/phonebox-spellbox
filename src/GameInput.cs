using System.Runtime.InteropServices;

namespace PhoneBox.Wow;

internal static class GameInput
{
    internal static nint FocusedWindow(int processId)
    {
        if (!OperatingSystem.IsWindows()) return 0;
        var window = GetForegroundWindow();
        return window != 0 && GetWindowThreadProcessId(window, out var owner) != 0 && owner == (uint)processId ? window : 0;
    }

    internal static bool Press(nint window, int processId, string shortcut)
    {
        var keys = shortcut.Split('+').Select(VirtualKey).ToArray();
        if (keys.Any(key => key == 0) || window == 0 || FocusedWindow(processId) != window) return false;
        if (new ushort[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(key => GetAsyncKeyState(key) < 0)) return false;
        var inputs = keys.Select(key => Key(key, false)).Concat(keys.Reverse().Select(key => Key(key, true))).ToArray();
        if (FocusedWindow(processId) != window) return false;
        var sent = (int)SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        if (sent > 0 && sent < inputs.Length)
        {
            // Release only those keys whose down event reached Windows but whose up event did not.
            var release = inputs.Skip(Math.Max(sent, keys.Length)).Where(input =>
                Array.IndexOf(keys, input.Data.Keyboard.VirtualKey) < sent).ToArray();
            if (release.Length > 0) SendInput((uint)release.Length, release, Marshal.SizeOf<Input>());
        }
        return sent == inputs.Length;
    }

    private static ushort VirtualKey(string key) => key switch
    {
        "ctrl" => 0xA2, "shift" => 0xA0, "alt" => 0xA4, "-" => 0xBD, "=" => 0xBB, "/" => 0xBF,
        [var c] when char.IsAsciiLetterOrDigit(c) => char.ToUpperInvariant(c),
        _ when key.StartsWith('f') && int.TryParse(key.AsSpan(1), out var number) && number is >= 1 and <= 12
            => (ushort)(0x70 + number - 1),
        _ => 0,
    };

    private static Input Key(ushort key, bool up) => new()
    {
        Type = 1,
        Data = new InputData { Keyboard = new KeyboardInput { VirtualKey = key, Flags = up ? 2U : 0U } },
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct Input { public uint Type; public InputData Data; }
    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        [FieldOffset(0)] public MouseInput Mouse; // sets the Windows union size on both x86 and x64
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput { public ushort VirtualKey, ScanCode; public uint Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput { public int X, Y; public uint Data, Flags, Time; public nuint Extra; }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(ushort key);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] inputs, int size);
}
