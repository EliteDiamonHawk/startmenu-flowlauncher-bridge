using StartFlowBridge.Native;

namespace StartFlowBridge.Tray;

internal static class ConsoleHost
{
    private static int _allocated;

    public static void Enable(bool enabled)
    {
        if (!enabled || Volatile.Read(ref _allocated) != 0)
        {
            return;
        }

        if (NativeMethods.AllocConsole())
        {
            Volatile.Write(ref _allocated, 1);
        }
    }

    public static void Disable()
    {
        if (Interlocked.Exchange(ref _allocated, 0) == 1)
        {
            NativeMethods.FreeConsole();
        }
    }
}
