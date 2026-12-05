using StartFlowBridge.Native;

namespace StartFlowBridge.Input;

internal readonly record struct BufferedKeyEvent(
    uint Message,
    uint VirtualKey,
    uint ScanCode,
    uint Flags,
    uint Timestamp)
{
    public bool IsKeyUp => Message is NativeConstants.WM_KEYUP or NativeConstants.WM_SYSKEYUP;

    public bool IsExtended => (Flags & NativeConstants.LLKHF_EXTENDED) != 0;
}
