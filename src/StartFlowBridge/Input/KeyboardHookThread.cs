using System.Runtime.InteropServices;
using StartFlowBridge.Coordination;
using StartFlowBridge.Flow;
using StartFlowBridge.Logging;
using StartFlowBridge.Native;
using StartFlowBridge.StartMenu;

namespace StartFlowBridge.Input;

internal sealed class KeyboardHookThread : IDisposable
{
    private readonly StartToFlowCoordinator _coordinator;
    private readonly StartMenuDetector _startMenuDetector;
    private readonly FlowProcessDetector _flowProcessDetector;
    private readonly ModifierTracker _modifierTracker;
    private readonly ManualResetEventSlim _ready = new(false);
    private readonly ManualResetEventSlim _stopped = new(false);
    private readonly Thread _thread;
    private NativeMethods.LowLevelKeyboardProc? _keyboardCallback;
    private NativeMethods.WinEventProc? _foregroundCallback;
    private nint _keyboardHook;
    private nint _foregroundHook;
    private uint _threadId;
    private Exception? _startupException;
    private int _stopRequested;

    public KeyboardHookThread(
        StartToFlowCoordinator coordinator,
        StartMenuDetector startMenuDetector,
        FlowProcessDetector flowProcessDetector,
        ModifierTracker modifierTracker)
    {
        _coordinator = coordinator;
        _startMenuDetector = startMenuDetector;
        _flowProcessDetector = flowProcessDetector;
        _modifierTracker = modifierTracker;
        _thread = new Thread(Run)
        {
            IsBackground = false,
            Name = "StartFlowBridge.Win32Hooks"
        };
    }

    public void Start()
    {
        _thread.Start();
        _ready.Wait();
        if (_startupException is not null)
        {
            throw new InvalidOperationException("The global Windows hooks could not be installed.", _startupException);
        }
    }

    public void WaitForExit() => _stopped.Wait();

    public void Stop()
    {
        if (Interlocked.Exchange(ref _stopRequested, 1) != 0)
        {
            return;
        }

        if (_threadId != 0)
        {
            NativeMethods.PostThreadMessage(_threadId, NativeConstants.WM_QUIT, 0, 0);
        }

        if (Thread.CurrentThread != _thread && _thread.IsAlive)
        {
            _thread.Join(TimeSpan.FromSeconds(2));
        }
    }

    private void Run()
    {
        try
        {
            _threadId = NativeMethods.GetCurrentThreadId();
            NativeMethods.PeekMessage(out _, nint.Zero, 0, 0, NativeConstants.PM_NOREMOVE);
            _keyboardCallback = KeyboardCallback;
            _foregroundCallback = ForegroundCallback;

            _keyboardHook = NativeMethods.SetWindowsHookEx(
                NativeConstants.WH_KEYBOARD_LL,
                _keyboardCallback,
                NativeMethods.GetModuleHandle(null),
                0);
            if (_keyboardHook == nint.Zero)
            {
                NativeMethods.ThrowLastWin32Error("SetWindowsHookEx failed");
            }

            _foregroundHook = NativeMethods.SetWinEventHook(
                NativeConstants.EVENT_SYSTEM_FOREGROUND,
                NativeConstants.EVENT_SYSTEM_FOREGROUND,
                nint.Zero,
                _foregroundCallback,
                0,
                0,
                NativeConstants.WINEVENT_OUTOFCONTEXT | NativeConstants.WINEVENT_SKIPOWNPROCESS);
            if (_foregroundHook == nint.Zero)
            {
                NativeMethods.ThrowLastWin32Error("SetWinEventHook failed");
            }

            BridgeLog.Debug("Keyboard and foreground hooks installed.");
            _ready.Set();

            while (Volatile.Read(ref _stopRequested) == 0)
            {
                var result = NativeMethods.GetMessage(out var message, nint.Zero, 0, 0);
                if (result <= 0)
                {
                    break;
                }

                NativeMethods.TranslateMessage(ref message);
                NativeMethods.DispatchMessage(ref message);
            }
        }
        catch (Exception exception)
        {
            _startupException = exception;
            BridgeLog.Error("Win32 hook thread failed.", exception);
            _ready.Set();
        }
        finally
        {
            if (_foregroundHook != nint.Zero)
            {
                NativeMethods.UnhookWinEvent(_foregroundHook);
                _foregroundHook = nint.Zero;
            }

            if (_keyboardHook != nint.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = nint.Zero;
            }

            BridgeLog.Debug("Keyboard and foreground hooks uninstalled.");
            _stopped.Set();
        }
    }

    private nint KeyboardCallback(int code, nuint wParam, nint lParam)
    {
        if (code < 0)
        {
            return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
        }

        KbdLlHookStruct data;
        try
        {
            data = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
        }
        catch (ArgumentException)
        {
            return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
        }

        if (data.ExtraInfo == unchecked((nuint)0x464C4F5742524944UL))
        {
            return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
        }

        var isInjected = (data.Flags & NativeConstants.LLKHF_INJECTED) != 0;
        if (!isInjected)
        {
            _modifierTracker.Update(data.VirtualKey, TypingTrigger.IsKeyUp((uint)wParam));
        }
        else
        {
            return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
        }

        var keyEvent = new BufferedKeyEvent((uint)wParam, data.VirtualKey, data.ScanCode, data.Flags, data.Time);
        var state = _coordinator.State;
        if (state is BridgeState.WaitingForFlow or BridgeState.Flushing)
        {
            return _coordinator.TryCapture(keyEvent)
                ? 1
                : NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
        }

        if (state != BridgeState.Idle || !TypingTrigger.IsKeyDown((uint)wParam) || !TypingTrigger.IsTypingTrigger(data.VirtualKey))
        {
            return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
        }

        if (_modifierTracker.IsCtrlAltOrWindowsHeld() ||
            !_startMenuDetector.TryGetInteractiveStart(out var start))
        {
            return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
        }

        BridgeLog.Info("Typing detected while Start menu is showing");

        if (!_flowProcessDetector.TryGetRunningFlowProcess(out var flowProcess) ||
            !_coordinator.TryBegin(flowProcess, start))
        {
            return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
        }

        if (!_coordinator.TryCapture(keyEvent))
        {
            return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
        }

        _coordinator.SignalStartTransaction();
        return 1;
    }

    private void ForegroundCallback(
        nint hook,
        uint eventType,
        nint hwnd,
        int objectId,
        int childId,
        uint eventThreadId,
        uint eventTime)
    {
        if (eventType != NativeConstants.EVENT_SYSTEM_FOREGROUND)
        {
            return;
        }

        _startMenuDetector.NotifyForegroundWindow(hwnd);
        _coordinator.NotifyForegroundChanged(hwnd);
    }

    public void Dispose()
    {
        Stop();
        _ready.Dispose();
        _stopped.Dispose();
    }
}
