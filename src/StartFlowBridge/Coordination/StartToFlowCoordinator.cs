using System.Diagnostics;
using StartFlowBridge.Configuration;
using StartFlowBridge.Flow;
using StartFlowBridge.Input;
using StartFlowBridge.Logging;
using StartFlowBridge.StartMenu;

namespace StartFlowBridge.Coordination;

internal sealed class FlowTransition
{
    public FlowTransition(int flowProcessId, StartWindowInfo originalStart, long startedTimestamp)
    {
        FlowProcessId = flowProcessId;
        OriginalStart = originalStart;
        StartedTimestamp = startedTimestamp;
    }

    public int FlowProcessId { get; }

    public StartWindowInfo OriginalStart { get; }

    public long StartedTimestamp { get; }
}

internal sealed class StartToFlowCoordinator : IDisposable
{
    private readonly AppSettings _settings;
    private readonly IStartMenuDetector _startMenuDetector;
    private readonly IStartMenuDismissor _startMenuDismissor;
    private readonly IFlowProcessDetector _flowProcessDetector;
    private readonly IFlowWindowDetector _flowWindowDetector;
    private readonly IFlowActivator _flowActivator;
    private readonly IKeyboardReplayer _keyboardReplayer;
    private readonly KeyboardEventBuffer _buffer;
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _worker;
    private SpinLock _captureGate = new(enableThreadOwnerTracking: false);
    private int _state = (int)BridgeState.Idle;
    private int _stopping;
    private int _bufferOverflowRequested;
    private FlowTransition? _transition;
    private nint _foregroundWindow;

    public StartToFlowCoordinator(
        AppSettings settings,
        IStartMenuDetector startMenuDetector,
        IStartMenuDismissor startMenuDismissor,
        IFlowProcessDetector flowProcessDetector,
        IFlowWindowDetector flowWindowDetector,
        IFlowActivator flowActivator,
        IKeyboardReplayer keyboardReplayer,
        KeyboardEventBuffer buffer)
    {
        _settings = settings;
        _startMenuDetector = startMenuDetector;
        _startMenuDismissor = startMenuDismissor;
        _flowProcessDetector = flowProcessDetector;
        _flowWindowDetector = flowWindowDetector;
        _flowActivator = flowActivator;
        _keyboardReplayer = keyboardReplayer;
        _buffer = buffer;
        _worker = new Thread(WorkerLoop)
        {
            IsBackground = true,
            Name = "StartFlowBridge.Coordinator"
        };
        _worker.Start();
    }

    public BridgeState State => (BridgeState)Volatile.Read(ref _state);

    public bool TryBegin(System.Diagnostics.Process flowProcess, StartWindowInfo originalStart)
    {
        if (Volatile.Read(ref _stopping) != 0)
        {
            return false;
        }

        int flowProcessId;
        try
        {
            flowProcessId = flowProcess.Id;
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        if (Interlocked.CompareExchange(ref _state, (int)BridgeState.WaitingForFlow, (int)BridgeState.Idle) != (int)BridgeState.Idle)
        {
            return false;
        }

        _buffer.Clear();
        _transition = new FlowTransition(flowProcessId, originalStart, Stopwatch.GetTimestamp());
        BridgeLog.Debug($"Transaction started startPid={originalStart.ProcessId} flowPid={flowProcessId}");
        return true;
    }

    public bool TryCapture(BufferedKeyEvent keyEvent)
    {
        var lockTaken = false;
        try
        {
            _captureGate.Enter(ref lockTaken);
            var state = State;
            if (state is not (BridgeState.WaitingForFlow or BridgeState.Flushing))
            {
                return false;
            }

            var captured = _buffer.TryEnqueue(keyEvent);
            if (!captured)
            {
                Interlocked.Exchange(ref _bufferOverflowRequested, 1);
                _wake.Set();
            }

            return captured;
        }
        finally
        {
            if (lockTaken)
            {
                _captureGate.Exit();
            }
        }
    }

    public void SignalStartTransaction() => _wake.Set();

    public void NotifyForegroundChanged(nint hwnd)
    {
        Volatile.Write(ref _foregroundWindow, hwnd);
        _wake.Set();
    }

    public void SignalBufferOverflow() => _wake.Set();

    private void WorkerLoop()
    {
        try
        {
            while (Volatile.Read(ref _stopping) == 0)
            {
                _wake.WaitOne(50);
                if (State == BridgeState.WaitingForFlow && _transition is not null)
                {
                    ProcessTransaction(_transition);
                }
            }

            if (_transition is not null && (State is BridgeState.WaitingForFlow or BridgeState.Flushing))
            {
                Abort(_transition, "shutdown");
            }

            _buffer.Clear();
            Volatile.Write(ref _state, (int)BridgeState.Stopped);
        }
        catch (Exception exception)
        {
            BridgeLog.Error("Coordinator worker failed.", exception);
            if (_transition is not null)
            {
                Abort(_transition, "worker failure");
            }

            _buffer.Clear();
            Volatile.Write(ref _state, (int)BridgeState.Stopped);
        }
    }

    private void ProcessTransaction(FlowTransition transition)
    {
        if (!_startMenuDismissor.TryDismiss(transition.OriginalStart) || !WaitForStartDismissal(transition))
        {
            Abort(transition, "Start menu dismissal failed");
            return;
        }

        if (!_flowActivator.Trigger())
        {
            Abort(transition, "activation failed");
            return;
        }

        var deadline = Stopwatch.GetTimestamp() +
                       (long)(_settings.FlowShowTimeoutMs / 1000d * Stopwatch.Frequency);

        while (Volatile.Read(ref _stopping) == 0)
        {
            if (Volatile.Read(ref _bufferOverflowRequested) != 0)
            {
                Abort(transition, "buffer limit exceeded");
                return;
            }

            if (!_flowProcessDetector.IsAlive(transition.FlowProcessId))
            {
                Abort(transition, "Flow process exited");
                return;
            }

            if (_flowWindowDetector.IsFlowForegroundAndVisible(transition.FlowProcessId))
            {
                BridgeLog.Info("Flow Launcher window detected; replaying buffered input");
                FlushToFlow(transition);
                return;
            }

            var remaining = deadline - Stopwatch.GetTimestamp();
            if (remaining <= 0)
            {
                if (_flowWindowDetector.IsFlowForegroundAndVisible(transition.FlowProcessId))
                {
                    BridgeLog.Info("Flow Launcher window visible at timeout boundary; replaying buffered input");
                    FlushToFlow(transition);
                }
                else
                {
                    Abort(transition, "timeout");
                }

                return;
            }

            var waitMilliseconds = (int)Math.Clamp(
                remaining * 1000d / Stopwatch.Frequency,
                1,
                25);
            _wake.WaitOne(waitMilliseconds);
        }

        Abort(transition, "shutdown");
    }

    private bool WaitForStartDismissal(FlowTransition transition)
    {
        var deadline = Stopwatch.GetTimestamp() +
                       (long)(_settings.StartDismissTimeoutMs / 1000d * Stopwatch.Frequency);

        while (Volatile.Read(ref _stopping) == 0)
        {
            if (!_startMenuDetector.IsExpectedStartInteractive(transition.OriginalStart))
            {
                BridgeLog.Info("Start menu dismissed");
                return true;
            }

            var remaining = deadline - Stopwatch.GetTimestamp();
            if (remaining <= 0)
            {
                BridgeLog.Warn("Start menu dismissal timed out");
                return false;
            }

            var waitMilliseconds = (int)Math.Clamp(
                remaining * 1000d / Stopwatch.Frequency,
                1,
                10);
            _wake.WaitOne(waitMilliseconds);
        }

        return false;
    }

    private void FlushToFlow(FlowTransition transition)
    {
        if (!TransitionState(BridgeState.WaitingForFlow, BridgeState.Flushing))
        {
            return;
        }

        var replayed = 0;
        try
        {
            while (true)
            {
                if (!_flowProcessDetector.IsAlive(transition.FlowProcessId) ||
                    !_flowWindowDetector.IsFlowForegroundAndVisible(transition.FlowProcessId))
                {
                    Abort(transition, "Flow lost foreground during replay");
                    return;
                }

                var batch = new List<BufferedKeyEvent>();
                _buffer.DrainTo(batch);
                if (batch.Count > 0)
                {
                    if (!_keyboardReplayer.Replay(
                            batch,
                            () => _flowProcessDetector.IsAlive(transition.FlowProcessId) &&
                                  _flowWindowDetector.IsFlowForegroundAndVisible(transition.FlowProcessId)))
                    {
                        Abort(transition, "Flow replay failed");
                        return;
                    }

                    replayed += batch.Count;
                    continue;
                }

                var lockTaken = false;
                try
                {
                    _captureGate.Enter(ref lockTaken);
                    if (_buffer.Count == 0)
                    {
                        if (Interlocked.CompareExchange(
                                ref _state,
                                (int)BridgeState.Idle,
                                (int)BridgeState.Flushing) == (int)BridgeState.Flushing)
                        {
                            _transition = null;
                            _bufferOverflowRequested = 0;
                            BridgeLog.Debug($"Transaction completed after {ElapsedMilliseconds(transition.StartedTimestamp)}ms; replayed {replayed} keyboard events.");
                            return;
                        }

                        return;
                    }
                }
                finally
                {
                    if (lockTaken)
                    {
                        _captureGate.Exit();
                    }
                }
            }
        }
        catch (Exception exception)
        {
            BridgeLog.Error("Flow replay failed unexpectedly.", exception);
            Abort(transition, "replay exception");
        }
    }

    private void Abort(FlowTransition transition, string reason)
    {
        var events = new List<BufferedKeyEvent>();
        var lockTaken = false;
        try
        {
            _captureGate.Enter(ref lockTaken);
            var state = State;
            if (state is BridgeState.WaitingForFlow or BridgeState.Flushing)
            {
                Interlocked.Exchange(ref _state, (int)BridgeState.Aborting);
                _buffer.DrainTo(events);
            }
        }
        finally
        {
            if (lockTaken)
            {
                _captureGate.Exit();
            }
        }

        _buffer.Clear();
        _bufferOverflowRequested = 0;
        _keyboardReplayer.RepairModifiers();
        _transition = null;
        Interlocked.Exchange(ref _state, (int)BridgeState.Idle);
        BridgeLog.Debug($"Transaction aborted reason={reason} after {ElapsedMilliseconds(transition.StartedTimestamp)}ms; discardedEvents={events.Count}");
    }

    private bool TransitionState(BridgeState from, BridgeState to)
    {
        var lockTaken = false;
        try
        {
            _captureGate.Enter(ref lockTaken);
            return Interlocked.CompareExchange(ref _state, (int)to, (int)from) == (int)from;
        }
        finally
        {
            if (lockTaken)
            {
                _captureGate.Exit();
            }
        }
    }

    private static long ElapsedMilliseconds(long startedTimestamp)
    {
        return (long)((Stopwatch.GetTimestamp() - startedTimestamp) * 1000d / Stopwatch.Frequency);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _stopping, 1) == 0)
        {
            _wake.Set();
            if (Thread.CurrentThread != _worker)
            {
                _worker.Join(TimeSpan.FromSeconds(2));
            }
        }

        _wake.Dispose();
    }
}
