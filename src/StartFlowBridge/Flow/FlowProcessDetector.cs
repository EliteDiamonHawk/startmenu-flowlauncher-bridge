using System.Diagnostics;
using StartFlowBridge.Configuration;
using StartFlowBridge.Logging;

namespace StartFlowBridge.Flow;

internal interface IFlowProcessDetector
{
    bool TryGetRunningFlowProcess(out Process process);

    bool IsAlive(int processId);
}

internal sealed class FlowProcessDetector : IFlowProcessDetector, IDisposable
{
    private readonly string _processName;
    private readonly int _sessionId;
    private readonly Thread _refreshThread;
    private readonly ManualResetEventSlim _stop = new(false);
    private readonly object _processLock = new();
    private readonly List<Process> _ownedProcesses = [];
    private Process? _cachedProcess;
    private int? _lastDetectedProcessId;

    public FlowProcessDetector(AppSettings settings)
    {
        _processName = settings.FlowProcessName;
        _sessionId = Process.GetCurrentProcess().SessionId;
        Refresh();

        _refreshThread = new Thread(RefreshLoop)
        {
            IsBackground = true,
            Name = "StartFlowBridge.FlowDetector"
        };
        _refreshThread.Start();
    }

    public bool TryGetRunningFlowProcess(out Process process)
    {
        process = Volatile.Read(ref _cachedProcess)!;
        if (process is null)
        {
            return false;
        }

        try
        {
            if (process.HasExited || process.SessionId != _sessionId)
            {
                return false;
            }

            return true;
        }
        catch (InvalidOperationException)
        {
            process = null!;
            return false;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            process = null!;
            return false;
        }
    }

    public bool IsAlive(int processId)
    {
        Process? process;
        lock (_processLock)
        {
            process = _ownedProcesses.FirstOrDefault(candidate =>
            {
                try
                {
                    return candidate.Id == processId;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            });
        }

        if (process is null)
        {
            return false;
        }

        try
        {
            return !process.HasExited && process.SessionId == _sessionId;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private void RefreshLoop()
    {
        while (!_stop.IsSet)
        {
            Refresh();
            _stop.Wait(100);
        }
    }

    private void Refresh()
    {
        Process? selected = null;
        try
        {
            foreach (var process in Process.GetProcessesByName(_processName))
            {
                try
                {
                    if (process.SessionId == _sessionId && !process.HasExited)
                    {
                        selected ??= process;
                        if (selected != process)
                        {
                            process.Dispose();
                        }
                    }
                    else
                    {
                        process.Dispose();
                    }
                }
                catch (InvalidOperationException)
                {
                    process.Dispose();
                }
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            BridgeLog.Warn("Could not refresh Flow process information.");
        }

        lock (_processLock)
        {
            if (selected is not null)
            {
                var cached = _cachedProcess;
                if (cached is not null && TryGetProcessId(cached) == TryGetProcessId(selected))
                {
                    selected.Dispose();
                    selected = cached;
                }
                else
                {
                    _ownedProcesses.Add(selected);
                }
            }

            Volatile.Write(ref _cachedProcess, selected);
        }

        var detectedProcessId = selected is null ? -1 : TryGetProcessId(selected);
        if (_lastDetectedProcessId != detectedProcessId)
        {
            if (detectedProcessId >= 0)
            {
                BridgeLog.Info($"Flow Launcher app detected pid={detectedProcessId}");
            }
            else
            {
                BridgeLog.Info("Flow Launcher app not detected");
            }

            _lastDetectedProcessId = detectedProcessId;
        }
    }

    private static int TryGetProcessId(Process process)
    {
        try
        {
            return process.Id;
        }
        catch (InvalidOperationException)
        {
            return -1;
        }
    }

    public void Dispose()
    {
        _stop.Set();
        if (Thread.CurrentThread != _refreshThread)
        {
            _refreshThread.Join(TimeSpan.FromSeconds(1));
        }

        lock (_processLock)
        {
            foreach (var process in _ownedProcesses)
            {
                process.Dispose();
            }

            _ownedProcesses.Clear();
            _cachedProcess = null;
        }

        _stop.Dispose();
    }
}
