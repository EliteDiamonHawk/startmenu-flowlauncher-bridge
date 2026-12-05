using System.Drawing;
using System.Windows.Forms;
using StartFlowBridge.Configuration;
using StartFlowBridge.Coordination;
using StartFlowBridge.Flow;
using StartFlowBridge.Input;
using StartFlowBridge.Logging;
using StartFlowBridge.StartMenu;

namespace StartFlowBridge.Tray;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly bool _verbose;
    private NotifyIcon? _notifyIcon;
    private StartMenuDetector? _startMenuDetector;
    private FlowProcessDetector? _flowProcessDetector;
    private StartToFlowCoordinator? _coordinator;
    private KeyboardHookThread? _hookThread;
    private int _shutdownStarted;

    public TrayApplicationContext(bool verbose)
    {
        _verbose = verbose;

        try
        {
            var settings = SettingsLoader.Load();
            var modifierTracker = new ModifierTracker();
            _startMenuDetector = new StartMenuDetector(settings);
            _flowProcessDetector = new FlowProcessDetector(settings);
            var flowWindowDetector = new FlowWindowDetector();
            var startMenuDismissor = new StartMenuDismissor(_startMenuDetector);
            var buffer = new KeyboardEventBuffer(settings.MaxBufferedEvents);
            var flowActivator = new FlowActivator(settings, modifierTracker);
            var keyboardReplayer = new KeyboardReplayer(modifierTracker);
            _coordinator = new StartToFlowCoordinator(
                settings,
                _startMenuDetector!,
                startMenuDismissor,
                _flowProcessDetector,
                flowWindowDetector,
                flowActivator,
                keyboardReplayer,
                buffer);
            _hookThread = new KeyboardHookThread(
                _coordinator!,
                _startMenuDetector!,
                _flowProcessDetector!,
                modifierTracker);

            _hookThread.Start();

            var statusItem = new ToolStripMenuItem("Status")
            {
                ToolTipText = "Show bridge status"
            };
            statusItem.Click += ShowStatus;

            var menu = new ContextMenuStrip();
            menu.Items.Add(statusItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, (_, _) => ExitThread());

            _notifyIcon = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = "StartFlowBridge",
                ContextMenuStrip = menu,
                Visible = true
            };
            _notifyIcon.DoubleClick += ShowStatus;
        }
        catch
        {
            DisposeRuntime();
            throw;
        }
    }

    private void ShowStatus(object? sender, EventArgs args)
    {
        var flowRunning = _flowProcessDetector is not null &&
                          _flowProcessDetector.TryGetRunningFlowProcess(out _);
        var flowStatus = flowRunning ? "detected" : "not detected";
        var bridgeState = _coordinator?.State.ToString() ?? "Stopped";
        var verboseStatus = _verbose ? "enabled" : "disabled";
        MessageBox.Show(
            $"StartFlowBridge is running.\nBridge state: {bridgeState}\nFlow process: {flowStatus}\nVerbose logging: {verboseStatus}",
            "StartFlowBridge",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    protected override void ExitThreadCore()
    {
        DisposeRuntime();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposeRuntime();
        }

        base.Dispose(disposing);
    }

    private void DisposeRuntime()
    {
        if (Interlocked.Exchange(ref _shutdownStarted, 1) != 0)
        {
            return;
        }

        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }

        _hookThread?.Dispose();
        _coordinator?.Dispose();
        _flowProcessDetector?.Dispose();
        _startMenuDetector?.Dispose();
        ConsoleHost.Disable();
    }
}
