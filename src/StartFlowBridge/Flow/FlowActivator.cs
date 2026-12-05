using System.Runtime.InteropServices;
using StartFlowBridge.Configuration;
using StartFlowBridge.Input;
using StartFlowBridge.Logging;
using StartFlowBridge.Native;

namespace StartFlowBridge.Flow;

internal interface IFlowActivator
{
    bool Trigger();
}

internal sealed class FlowActivator : IFlowActivator
{
    private static readonly nuint InjectionTag = unchecked((nuint)0x464C4F5742524944UL);

    private readonly HotkeySpec _hotkey;
    private readonly ModifierTracker _modifierTracker;
    private readonly string _hotkeyText;

    public FlowActivator(AppSettings settings, ModifierTracker modifierTracker)
    {
        if (!HotkeyParser.TryParse(settings.FlowHotkey, out _hotkey, out var error))
        {
            throw new InvalidDataException(error);
        }

        _modifierTracker = modifierTracker;
        _hotkeyText = settings.FlowHotkey;
    }

    public bool Trigger()
    {
        BridgeLog.Info($"Triggering Flow Launcher hotkey '{_hotkeyText}'");
        var inputs = new List<NativeInput>(12);
        var physical = _modifierTracker.Snapshot;
        var normalizedShift = false;

        if ((_hotkey.Modifiers & HotkeyModifiers.Shift) == 0)
        {
            normalizedShift = AddShiftReleases(inputs, physical);
        }

        AddModifierInputs(inputs, _hotkey.Modifiers, keyUp: false);
        inputs.Add(CreateVirtualKeyInput(_hotkey.VirtualKey, keyUp: false));
        inputs.Add(CreateVirtualKeyInput(_hotkey.VirtualKey, keyUp: true));
        AddModifierInputs(inputs, _hotkey.Modifiers, keyUp: true);

        if (!SendInputs(inputs))
        {
            return false;
        }

        if (normalizedShift)
        {
            var restores = new List<NativeInput>(2);
            AddShiftRestores(restores);
            if (restores.Count > 0 && !SendInputs(restores))
            {
                return false;
            }
        }

        BridgeLog.Info("Flow Launcher hotkey injected successfully");
        return true;
    }

    private static bool SendInputs(IReadOnlyCollection<NativeInput> inputs)
    {
        try
        {
            var inputArray = inputs.ToArray();
            var sent = NativeMethods.SendInput((uint)inputArray.Length, inputArray, Marshal.SizeOf<NativeInput>());
            if (sent == inputArray.Length)
            {
                return true;
            }

            BridgeLog.Warn("Flow activation hotkey could not be fully injected.");
            return false;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            BridgeLog.Error("Flow activation failed.", exception);
            return false;
        }
    }

    private bool AddShiftReleases(ICollection<NativeInput> inputs, PhysicalModifiers physical)
    {
        var added = false;
        if ((physical & PhysicalModifiers.LeftShift) != 0)
        {
            inputs.Add(CreateVirtualKeyInput(NativeConstants.VK_LSHIFT, keyUp: true));
            added = true;
        }

        if ((physical & PhysicalModifiers.RightShift) != 0)
        {
            inputs.Add(CreateVirtualKeyInput(NativeConstants.VK_RSHIFT, keyUp: true));
            added = true;
        }

        return added;
    }

    private void AddShiftRestores(ICollection<NativeInput> inputs)
    {
        var current = _modifierTracker.Snapshot;
        if ((current & PhysicalModifiers.LeftShift) != 0)
        {
            inputs.Add(CreateVirtualKeyInput(NativeConstants.VK_LSHIFT, keyUp: false));
        }

        if ((current & PhysicalModifiers.RightShift) != 0)
        {
            inputs.Add(CreateVirtualKeyInput(NativeConstants.VK_RSHIFT, keyUp: false));
        }
    }

    private static void AddModifierInputs(ICollection<NativeInput> inputs, HotkeyModifiers modifiers, bool keyUp)
    {
        if ((modifiers & HotkeyModifiers.Control) != 0)
        {
            inputs.Add(CreateVirtualKeyInput(NativeConstants.VK_LCONTROL, keyUp));
        }

        if ((modifiers & HotkeyModifiers.Alt) != 0)
        {
            inputs.Add(CreateVirtualKeyInput(NativeConstants.VK_LMENU, keyUp));
        }

        if ((modifiers & HotkeyModifiers.Shift) != 0)
        {
            inputs.Add(CreateVirtualKeyInput(NativeConstants.VK_LSHIFT, keyUp));
        }

        if ((modifiers & HotkeyModifiers.Windows) != 0)
        {
            inputs.Add(CreateVirtualKeyInput(NativeConstants.VK_LWIN, keyUp));
        }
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
                    ScanCode = 0,
                    Flags = keyUp ? NativeConstants.KEYEVENTF_KEYUP : 0,
                    Time = 0,
                    ExtraInfo = InjectionTag
                }
            }
        };
    }
}
