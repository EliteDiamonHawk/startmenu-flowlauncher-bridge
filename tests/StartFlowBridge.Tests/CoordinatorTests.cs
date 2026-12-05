using System.Diagnostics;
using StartFlowBridge.Configuration;
using StartFlowBridge.Coordination;
using StartFlowBridge.Flow;
using StartFlowBridge.Input;
using StartFlowBridge.StartMenu;

namespace StartFlowBridge.Tests;

[TestClass]
public sealed class CoordinatorTests
{
    [TestMethod]
    public void SuccessfulTransactionReplaysBufferedEventsAndReturnsToIdle()
    {
        var settings = new AppSettings { FlowShowTimeoutMs = 250 };
        var sequence = new List<string>();
        var start = new FakeStartMenuDetector { IsExpected = true };
        var dismissor = new FakeStartMenuDismissor(start, sequence);
        var process = new FakeFlowProcessDetector { Alive = true };
        var window = new FakeFlowWindowDetector { Ready = true };
        var activator = new FakeFlowActivator(sequence);
        var replayer = new FakeKeyboardReplayer(sequence);
        using var coordinator = new StartToFlowCoordinator(
            settings,
            start,
            dismissor,
            process,
            window,
            activator,
            replayer,
            new KeyboardEventBuffer(settings.MaxBufferedEvents));

        using var currentProcess = Process.GetCurrentProcess();
        var originalStart = new StartWindowInfo((nint)123, 456);
        var key = new BufferedKeyEvent(0x100, 0x41, 0x1E, 0, 1);

        Assert.IsTrue(coordinator.TryBegin(currentProcess, originalStart));
        Assert.IsTrue(coordinator.TryCapture(key));
        coordinator.SignalStartTransaction();

        Assert.IsTrue(SpinWait.SpinUntil(() => coordinator.State == BridgeState.Idle, TimeSpan.FromSeconds(2)));
        Assert.AreEqual(1, activator.TriggerCount);
        CollectionAssert.AreEqual(new[] { key }, replayer.ReplayedEvents);
        CollectionAssert.AreEqual(new[] { "dismiss", "activate", "replay" }, sequence);
    }

    [TestMethod]
    public void TimeoutDiscardsBufferedInputWhenFlowCannotBecomeReady()
    {
        var settings = new AppSettings { FlowShowTimeoutMs = 250 };
        var start = new FakeStartMenuDetector { IsExpected = true };
        var dismissor = new FakeStartMenuDismissor(start, []);
        var process = new FakeFlowProcessDetector { Alive = true };
        var window = new FakeFlowWindowDetector { Ready = false };
        var activator = new FakeFlowActivator();
        var replayer = new FakeKeyboardReplayer();
        using var coordinator = new StartToFlowCoordinator(
            settings,
            start,
            dismissor,
            process,
            window,
            activator,
            replayer,
            new KeyboardEventBuffer(settings.MaxBufferedEvents));

        using var currentProcess = Process.GetCurrentProcess();
        var key = new BufferedKeyEvent(0x100, 0x41, 0x1E, 0, 1);
        Assert.IsTrue(coordinator.TryBegin(currentProcess, new StartWindowInfo((nint)123, 456)));
        Assert.IsTrue(coordinator.TryCapture(key));
        coordinator.SignalStartTransaction();

        Assert.IsTrue(SpinWait.SpinUntil(() => coordinator.State == BridgeState.Idle, TimeSpan.FromSeconds(2)));
        CollectionAssert.AreEqual(Array.Empty<BufferedKeyEvent>(), replayer.ReplayedEvents);
        Assert.AreEqual(1, replayer.RepairCount);
    }

    private sealed class FakeStartMenuDismissor : IStartMenuDismissor
    {
        private readonly FakeStartMenuDetector _start;
        private readonly List<string> _sequence;

        public FakeStartMenuDismissor(FakeStartMenuDetector start, List<string> sequence)
        {
            _start = start;
            _sequence = sequence;
        }

        public bool TryDismiss(StartWindowInfo expected)
        {
            _sequence.Add("dismiss");
            _start.IsExpected = false;
            return true;
        }
    }

    private sealed class FakeStartMenuDetector : IStartMenuDetector
    {
        public bool IsExpected { get; set; }

        public bool TryGetInteractiveStart(out StartWindowInfo window)
        {
            window = new StartWindowInfo((nint)123, 456);
            return true;
        }

        public bool IsExpectedStartInteractive(StartWindowInfo expected) => IsExpected;
    }

    private sealed class FakeFlowProcessDetector : IFlowProcessDetector
    {
        public bool Alive { get; set; }

        public bool TryGetRunningFlowProcess(out Process process)
        {
            process = Process.GetCurrentProcess();
            return Alive;
        }

        public bool IsAlive(int processId) => Alive;
    }

    private sealed class FakeFlowWindowDetector : IFlowWindowDetector
    {
        public bool Ready { get; set; }

        public bool IsFlowForegroundAndVisible(int expectedProcessId) => Ready;

        public bool IsExpectedFlowWindow(nint hwnd, int expectedProcessId) => Ready;

    }

    private sealed class FakeFlowActivator : IFlowActivator
    {
        private readonly List<string> _sequence;

        public FakeFlowActivator(List<string>? sequence = null)
        {
            _sequence = sequence ?? [];
        }

        public int TriggerCount { get; private set; }

        public bool Trigger()
        {
            TriggerCount++;
            _sequence.Add("activate");
            return true;
        }
    }

    private sealed class FakeKeyboardReplayer : IKeyboardReplayer
    {
        private readonly List<string> _sequence;

        public FakeKeyboardReplayer(List<string>? sequence = null)
        {
            _sequence = sequence ?? [];
        }

        public List<BufferedKeyEvent> ReplayedEvents { get; } = [];

        public int RepairCount { get; private set; }

        public bool Replay(IReadOnlyCollection<BufferedKeyEvent> events, Func<bool> targetIsSafe)
        {
            if (!targetIsSafe())
            {
                return false;
            }

            ReplayedEvents.AddRange(events);
            _sequence.Add("replay");
            return true;
        }

        public void RepairModifiers()
        {
            RepairCount++;
        }
    }
}
