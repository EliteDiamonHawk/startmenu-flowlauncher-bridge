using System.Runtime.InteropServices;
using StartFlowBridge.Logging;
using StartFlowBridge.Native;

namespace StartFlowBridge.StartMenu;

internal interface IStartMenuDismissor
{
    bool TryDismiss(StartWindowInfo expected);
}

internal sealed class StartMenuDismissor : IStartMenuDismissor
{
    private static readonly nuint InjectionTag = unchecked((nuint)0x464C4F5742524944UL);
    private readonly IStartMenuDetector _detector;

    public StartMenuDismissor(IStartMenuDetector detector)
    {
        _detector = detector;
    }

    public bool TryDismiss(StartWindowInfo expected)
    {
        if (!_detector.IsExpectedStartInteractive(expected))
        {
            BridgeLog.Warn("Start menu was no longer interactive before dismissal.");
            return false;
        }

        var inputs = new[]
        {
            CreateEscapeInput(keyUp: false),
            CreateEscapeInput(keyUp: true)
        };

        try
        {
            BridgeLog.Info("Dismissing Start menu with Escape before opening Flow Launcher");
            var sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeInput>());
            if (sent != inputs.Length)
            {
                BridgeLog.Warn("Start menu dismissal input was not fully injected.");
                return false;
            }

            return true;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or System.ComponentModel.Win32Exception)
        {
            BridgeLog.Error("Start menu dismissal failed.", exception);
            return false;
        }
    }

    private static NativeInput CreateEscapeInput(bool keyUp)
    {
        return new NativeInput
        {
            Type = NativeConstants.INPUT_KEYBOARD,
            Data = new InputUnion
            {
                KeyboardInput = new KeybdInput
                {
                    VirtualKey = NativeConstants.VK_ESCAPE,
                    Flags = keyUp ? NativeConstants.KEYEVENTF_KEYUP : 0,
                    ExtraInfo = InjectionTag
                }
            }
        };
    }
}
