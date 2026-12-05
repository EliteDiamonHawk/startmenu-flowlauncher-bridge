using StartFlowBridge.Configuration;
using StartFlowBridge.Coordination;
using StartFlowBridge.Flow;
using StartFlowBridge.Input;
using StartFlowBridge.Logging;
using StartFlowBridge.StartMenu;
using StartFlowBridge.Tray;
using System.Windows.Forms;

namespace StartFlowBridge;

internal static class Program
{
    private static readonly Mutex SingleInstanceMutex = new(false, "StartFlowBridge.SingleInstance");

    [STAThread]
    private static void Main(string[] args)
    {
        var verbose = args.Any(argument =>
            string.Equals(argument, "--verbose", StringComparison.OrdinalIgnoreCase));
        BridgeLog.Configure(verbose);
        ConsoleHost.Enable(verbose);

        if (!SingleInstanceMutex.WaitOne(TimeSpan.Zero))
        {
            BridgeLog.Warn("Another StartFlowBridge instance is already running.");
            return;
        }

        try
        {
            ApplicationConfiguration.Initialize();
            using var context = new TrayApplicationContext(verbose);
            Application.Run(context);
        }
        catch (Exception exception)
        {
            BridgeLog.Error("StartFlowBridge terminated unexpectedly.", exception);
        }
        finally
        {
            SingleInstanceMutex.ReleaseMutex();
            SingleInstanceMutex.Dispose();
        }
    }
}
