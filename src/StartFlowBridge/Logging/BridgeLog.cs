using System.Diagnostics;

namespace StartFlowBridge.Logging;

internal static class BridgeLog
{
    private static int _verbose;

    public static void Configure(bool verbose)
    {
        Volatile.Write(ref _verbose, verbose ? 1 : 0);
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Debug(string message) => Write("DEBUG", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? exception = null)
    {
        Write("ERROR", exception is null ? message : $"{message}: {exception.Message}");
    }

    private static void Write(string level, string message)
    {
        if (Volatile.Read(ref _verbose) == 0)
        {
            return;
        }

        var line = $"{DateTime.Now:HH:mm:ss.fff} [{level}] {message}";
        Trace.WriteLine(line);

        try
        {
            Console.WriteLine(line);
        }
        catch (IOException)
        {
            // Console output is best-effort when launched without a console host.
        }
    }
}
