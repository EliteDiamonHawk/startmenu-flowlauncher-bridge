using System.Runtime.InteropServices;

namespace StartFlowBridge.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct KbdLlHookStruct
{
    public uint VirtualKey;
    public uint ScanCode;
    public uint Flags;
    public uint Time;
    public nuint ExtraInfo;
}

[StructLayout(LayoutKind.Sequential)]
internal struct GuiThreadInfo
{
    public uint Size;
    public uint Flags;
    public nint HwndActive;
    public nint HwndFocus;
    public nint HwndCapture;
    public nint HwndMenuOwner;
    public nint HwndMoveSize;
    public nint HwndCaret;
}

[StructLayout(LayoutKind.Sequential)]
internal struct Message
{
    public nint Hwnd;
    public uint MessageId;
    public nuint WParam;
    public nint LParam;
    public uint Time;
    public Point Point;
    public uint Private;
}

[StructLayout(LayoutKind.Sequential)]
internal struct Point
{
    public int X;
    public int Y;
}

[StructLayout(LayoutKind.Sequential)]
internal struct KeybdInput
{
    public ushort VirtualKey;
    public ushort ScanCode;
    public uint Flags;
    public uint Time;
    public nuint ExtraInfo;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MouseInput
{
    public int X;
    public int Y;
    public uint MouseData;
    public uint Flags;
    public uint Time;
    public nuint ExtraInfo;
}

[StructLayout(LayoutKind.Sequential)]
internal struct HardwareInput
{
    public uint Message;
    public ushort ParameterLow;
    public ushort ParameterHigh;
}

[StructLayout(LayoutKind.Explicit)]
internal struct InputUnion
{
    [FieldOffset(0)]
    public MouseInput MouseInput;

    [FieldOffset(0)]
    public KeybdInput KeyboardInput;

    [FieldOffset(0)]
    public HardwareInput HardwareInput;
}

[StructLayout(LayoutKind.Sequential)]
internal struct NativeInput
{
    public uint Type;
    public InputUnion Data;
}
