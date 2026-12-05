using StartFlowBridge.Native;

namespace StartFlowBridge.Input;

[Flags]
internal enum PhysicalModifiers
{
    None = 0,
    LeftShift = 1 << 0,
    RightShift = 1 << 1,
    LeftControl = 1 << 2,
    RightControl = 1 << 3,
    LeftAlt = 1 << 4,
    RightAlt = 1 << 5,
    LeftWindows = 1 << 6,
    RightWindows = 1 << 7
}

internal sealed class ModifierTracker
{
    private int _state;

    public PhysicalModifiers Snapshot => (PhysicalModifiers)Volatile.Read(ref _state);

    public void Update(uint virtualKey, bool isKeyUp)
    {
        var modifier = virtualKey switch
        {
            NativeConstants.VK_LSHIFT => PhysicalModifiers.LeftShift,
            NativeConstants.VK_RSHIFT => PhysicalModifiers.RightShift,
            NativeConstants.VK_SHIFT => PhysicalModifiers.LeftShift,
            NativeConstants.VK_LCONTROL => PhysicalModifiers.LeftControl,
            NativeConstants.VK_RCONTROL => PhysicalModifiers.RightControl,
            NativeConstants.VK_CONTROL => PhysicalModifiers.LeftControl,
            NativeConstants.VK_LMENU => PhysicalModifiers.LeftAlt,
            NativeConstants.VK_RMENU => PhysicalModifiers.RightAlt,
            NativeConstants.VK_MENU => PhysicalModifiers.LeftAlt,
            NativeConstants.VK_LWIN => PhysicalModifiers.LeftWindows,
            NativeConstants.VK_RWIN => PhysicalModifiers.RightWindows,
            _ => PhysicalModifiers.None
        };

        if (modifier == PhysicalModifiers.None)
        {
            return;
        }

        while (true)
        {
            var current = (PhysicalModifiers)Volatile.Read(ref _state);
            var updated = isKeyUp ? current & ~modifier : current | modifier;
            if (Interlocked.CompareExchange(ref _state, (int)updated, (int)current) == (int)current)
            {
                return;
            }
        }
    }

    public bool IsHeld(PhysicalModifiers modifier) => (Snapshot & modifier) != 0;

    public bool IsCtrlAltOrWindowsHeld()
    {
        return (Snapshot & (PhysicalModifiers.LeftControl |
                            PhysicalModifiers.RightControl |
                            PhysicalModifiers.LeftAlt |
                            PhysicalModifiers.RightAlt |
                            PhysicalModifiers.LeftWindows |
                            PhysicalModifiers.RightWindows)) != 0;
    }
}
