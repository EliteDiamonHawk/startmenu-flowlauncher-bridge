using System.Diagnostics;
using StartFlowBridge.Configuration;
using StartFlowBridge.Logging;
using StartFlowBridge.Native;

namespace StartFlowBridge.StartMenu;

internal readonly record struct StartWindowInfo(nint Hwnd, uint ProcessId);

internal interface IStartMenuDetector
{
    bool TryGetInteractiveStart(out StartWindowInfo window);

    bool IsExpectedStartInteractive(StartWindowInfo expected);
}

internal sealed class StartMenuDetector : IStartMenuDetector, IDisposable
{
    private readonly bool _includeLegacyShell;
    private readonly int _sessionId;
    private readonly Thread _refreshThread;
    private readonly ManualResetEventSlim _stop = new(false);
    private int _refreshRequested = 1;
    private uint[] _knownStartProcessIds = [];
    private bool? _lastInteractiveState;

    public StartMenuDetector(AppSettings settings)
    {
        _includeLegacyShell = settings.EnableLegacyShellExperienceHostFallback;
        _sessionId = Process.GetCurrentProcess().SessionId;
        _refreshThread = new Thread(RefreshLoop)
        {
            IsBackground = true,
            Name = "StartFlowBridge.StartDetector"
        };
        RefreshKnownStartProcesses();
        _refreshThread.Start();
    }

    public bool TryGetInteractiveStart(out StartWindowInfo window)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == nint.Zero || !IsKnownStartWindow(foreground, out var processId))
        {
            window = default;
            return false;
        }

        if (!IsVisibleAndUncloaked(foreground) || !PassesFocusSanityCheck(foreground, processId))
        {
            window = default;
            return false;
        }

        window = new StartWindowInfo(foreground, processId);
        return true;
    }

    public bool IsExpectedStartInteractive(StartWindowInfo expected)
    {
        if (expected.Hwnd == nint.Zero)
        {
            return false;
        }

        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground != expected.Hwnd)
        {
            return false;
        }

        NativeMethods.GetWindowThreadProcessId(foreground, out var processId);
        return processId == expected.ProcessId
            && IsKnownStartProcess(processId)
            && IsVisibleAndUncloaked(foreground)
            && PassesFocusSanityCheck(foreground, processId);
    }

    public void NotifyForegroundWindow(nint hwnd)
    {
        if (hwnd == nint.Zero)
        {
            return;
        }

        NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
        if (!IsKnownStartProcess(processId))
        {
            Interlocked.Exchange(ref _refreshRequested, 1);
        }
    }

    private bool IsKnownStartWindow(nint hwnd, out uint processId)
    {
        NativeMethods.GetWindowThreadProcessId(hwnd, out processId);
        return IsKnownStartProcess(processId);
    }

    private bool IsKnownStartProcess(uint processId)
    {
        return Array.IndexOf(Volatile.Read(ref _knownStartProcessIds), processId) >= 0;
    }

    private static bool IsVisibleAndUncloaked(nint hwnd)
    {
        if (!NativeMethods.IsWindowVisible(hwnd))
        {
            return false;
        }

        try
        {
            var result = NativeMethods.DwmGetWindowAttribute(
                hwnd,
                NativeConstants.DWMWA_CLOAKED,
                out var cloaked,
                sizeof(int));

            return result == 0 && cloaked == 0;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            BridgeLog.Warn("DWM cloaking could not be queried; failing open.");
            return false;
        }
    }

    private bool PassesFocusSanityCheck(nint hwnd, uint expectedProcessId)
    {
        var threadId = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        if (threadId == 0)
        {
            return false;
        }

        var info = new GuiThreadInfo { Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<GuiThreadInfo>() };
        if (!NativeMethods.GetGUIThreadInfo(threadId, ref info) || info.HwndFocus == nint.Zero)
        {
            return true;
        }

        NativeMethods.GetWindowThreadProcessId(info.HwndFocus, out var focusProcessId);
        return focusProcessId == expectedProcessId;
    }

    private void RefreshLoop()
    {
        while (!_stop.IsSet)
        {
            if (Interlocked.Exchange(ref _refreshRequested, 0) != 0)
            {
                RefreshKnownStartProcesses();
            }

            MonitorInteractiveState();
            _stop.Wait(100);
        }
    }

    private void MonitorInteractiveState()
    {
        var isInteractive = TryGetInteractiveStart(out var window);
        if (_lastInteractiveState == isInteractive)
        {
            return;
        }

        if (isInteractive)
        {
            BridgeLog.Info($"Start menu showing hwnd=0x{window.Hwnd.ToInt64():X} pid={window.ProcessId}");
        }
        else if (_lastInteractiveState is true)
        {
            BridgeLog.Info("Start menu hiding");
        }

        _lastInteractiveState = isInteractive;
    }

    private void RefreshKnownStartProcesses()
    {
        var names = _includeLegacyShell
            ? new[] { "StartMenuExperienceHost", "ShellExperienceHost" }
            : new[] { "StartMenuExperienceHost" };
        var processIds = new List<uint>();

        foreach (var name in names)
        {
            try
            {
                foreach (var process in Process.GetProcessesByName(name))
                {
                    try
                    {
                        if (process.SessionId == _sessionId)
                        {
                            processIds.Add((uint)process.Id);
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        // The shell can exit between enumeration and inspection.
                    }
                    finally
                    {
                        process.Dispose();
                    }
                }
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                BridgeLog.Warn($"Could not refresh {name} process information.");
            }
        }

        Volatile.Write(ref _knownStartProcessIds, processIds.Distinct().ToArray());
    }

    public void Dispose()
    {
        _stop.Set();
        if (Thread.CurrentThread != _refreshThread)
        {
            _refreshThread.Join(TimeSpan.FromSeconds(1));
        }

        _stop.Dispose();
    }
}
