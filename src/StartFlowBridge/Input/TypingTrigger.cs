using StartFlowBridge.Native;

namespace StartFlowBridge.Input;

internal static class TypingTrigger
{
    public static bool IsTypingTrigger(uint virtualKey)
    {
        return virtualKey is >= 0x41 and <= 0x5A
            or >= 0x30 and <= 0x39
            or >= 0x60 and <= 0x69
            or NativeConstants.VK_SPACE
            or NativeConstants.VK_OEM_1
            or NativeConstants.VK_OEM_PLUS
            or NativeConstants.VK_OEM_COMMA
            or NativeConstants.VK_OEM_MINUS
            or NativeConstants.VK_OEM_PERIOD
            or NativeConstants.VK_OEM_2
            or NativeConstants.VK_OEM_3
            or NativeConstants.VK_OEM_4
            or NativeConstants.VK_OEM_5
            or NativeConstants.VK_OEM_6
            or NativeConstants.VK_OEM_7
            or NativeConstants.VK_OEM_8;
    }

    public static bool IsKeyDown(uint message)
    {
        return message is NativeConstants.WM_KEYDOWN or NativeConstants.WM_SYSKEYDOWN;
    }

    public static bool IsKeyUp(uint message)
    {
        return message is NativeConstants.WM_KEYUP or NativeConstants.WM_SYSKEYUP;
    }
}
