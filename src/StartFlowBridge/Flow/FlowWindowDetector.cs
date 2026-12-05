using StartFlowBridge.Native;

namespace StartFlowBridge.Flow;

internal interface IFlowWindowDetector
{
    bool IsFlowForegroundAndVisible(int expectedProcessId);

    bool IsExpectedFlowWindow(nint hwnd, int expectedProcessId);
}

internal sealed class FlowWindowDetector : IFlowWindowDetector
{
    public bool IsFlowForegroundAndVisible(int expectedProcessId)
    {
        return IsExpectedFlowWindow(NativeMethods.GetForegroundWindow(), expectedProcessId);
    }

    public bool IsExpectedFlowWindow(nint hwnd, int expectedProcessId)
    {
        if (hwnd == nint.Zero)
        {
            return false;
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
        if (processId != expectedProcessId || !NativeMethods.IsWindowVisible(hwnd))
        {
            return false;
        }

        var result = NativeMethods.DwmGetWindowAttribute(
            hwnd,
            NativeConstants.DWMWA_CLOAKED,
            out var cloaked,
            sizeof(int));
        if (result != 0 || cloaked != 0)
        {
            return false;
        }

        return true;
    }
}
