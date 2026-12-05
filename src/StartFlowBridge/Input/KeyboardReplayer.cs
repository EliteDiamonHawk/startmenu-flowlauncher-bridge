using System.Runtime.InteropServices;
using StartFlowBridge.Logging;
using StartFlowBridge.Native;

namespace StartFlowBridge.Input;

internal interface IKeyboardReplayer
{
    bool Replay(IReadOnlyCollection<BufferedKeyEvent> events, Func<bool> targetIsSafe);

    void RepairModifiers();
}

internal sealed class KeyboardReplayer : IKeyboardReplayer
{
    private static readonly nuint InjectionTag = unchecked((nuint)0x464C4F5742524944UL);
    private readonly ModifierTracker _modifierTracker;

    public KeyboardReplayer(ModifierTracker modifierTracker)
    {
        _modifierTracker = modifierTracker;
    }

    public bool Replay(IReadOnlyCollection<BufferedKeyEvent> events, Func<bool> targetIsSafe)
    {
        if (events.Count == 0)
        {
            return true;
        }

        if (!targetIsSafe())
        {
            return false;
        }

        var inputs = new NativeInput[events.Count];
        var index = 0;
        foreach (var keyEvent in events)
        {
            inputs[index++] = CreateInput(keyEvent);
        }

        try
        {
            var sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeInput>());
            if (sent != inputs.Length)
            {
                BridgeLog.Warn($"Only {sent} of {inputs.Length} buffered keyboard events were replayed.");
                return false;
            }

            return true;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            BridgeLog.Error("Buffered keyboard replay failed.", exception);
            return false;
        }
    }

    public void RepairModifiers()
    {
        var physical = _modifierTracker.Snapshot;
        var modifierStates = new[]
        {
            (NativeConstants.VK_LSHIFT, PhysicalModifiers.LeftShift),
            (NativeConstants.VK_RSHIFT, PhysicalModifiers.RightShift),
            (NativeConstants.VK_LCONTROL, PhysicalModifiers.LeftControl),
            (NativeConstants.VK_RCONTROL, PhysicalModifiers.RightControl),
            (NativeConstants.VK_LMENU, PhysicalModifiers.LeftAlt),
            (NativeConstants.VK_RMENU, PhysicalModifiers.RightAlt),
            (NativeConstants.VK_LWIN, PhysicalModifiers.LeftWindows),
            (NativeConstants.VK_RWIN, PhysicalModifiers.RightWindows)
        };

        var inputs = modifierStates
            .Select(state => CreateVirtualKeyInput(
                state.Item1,
                keyUp: (physical & state.Item2) == 0))
            .ToArray();

        try
        {
            NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeInput>());
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            BridgeLog.Error("Modifier repair failed.", exception);
        }
    }

    private static NativeInput CreateInput(BufferedKeyEvent keyEvent)
    {
        var flags = NativeConstants.KEYEVENTF_SCANCODE;
        if (keyEvent.IsExtended)
        {
            flags |= NativeConstants.KEYEVENTF_EXTENDEDKEY;
        }

        if (keyEvent.IsKeyUp)
        {
            flags |= NativeConstants.KEYEVENTF_KEYUP;
        }

        return new NativeInput
        {
            Type = NativeConstants.INPUT_KEYBOARD,
            Data = new InputUnion
            {
                KeyboardInput = new KeybdInput
                {
                    VirtualKey = keyEvent.ScanCode == 0 ? (ushort)keyEvent.VirtualKey : (ushort)0,
                    ScanCode = (ushort)keyEvent.ScanCode,
                    Flags = keyEvent.ScanCode == 0 ? flags & ~NativeConstants.KEYEVENTF_SCANCODE : flags,
                    Time = 0,
                    ExtraInfo = InjectionTag
                }
            }
        };
    }

    private static NativeInput CreateVirtualKeyInput(ushort virtualKey, bool keyUp)
    {
        return new NativeInput
        {
            Type = NativeConstants.INPUT_KEYBOARD,
            Data = new InputUnion
            {
                KeyboardInput = new KeybdInput
                {
                    VirtualKey = virtualKey,
                    Flags = keyUp ? NativeConstants.KEYEVENTF_KEYUP : 0,
                    ExtraInfo = InjectionTag
                }
            }
        };
    }
}
