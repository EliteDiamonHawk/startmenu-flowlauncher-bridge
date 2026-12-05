# Architecture

## Runtime flow

### Detect Start

`StartMenuDetector` refreshes the shell process IDs for the current Windows session. It accepts Start only when the live foreground window belongs to a known shell process and passes these checks:

- The window is visible.
- DWM does not report it as cloaked.
- The window's focus belongs to the shell process when Windows reports a focus handle.

### Capture input

`KeyboardHookThread` owns the low-level keyboard hook and foreground WinEvent hook. It starts a transaction only when:

- Start is the verified foreground surface.
- Flow Launcher is running in the current session.
- The key is a typing trigger.
- Ctrl, Alt, and Windows modifiers are not held.

The hook consumes the first qualifying key and sends later physical key events to the bounded in-memory buffer while the transaction runs.

### Open Flow and replay input

`StartToFlowCoordinator` runs the transition on a worker thread:

1. `StartMenuDismissor` injects an Escape key to close Start.
2. `FlowActivator` injects the configured Flow hotkey.
3. The coordinator waits until Flow is the visible foreground window.
4. `KeyboardReplayer` replays the buffered events in order.
5. The bridge returns to its idle state.

The bridge tags its own injected events. The keyboard hook ignores those tagged events, which prevents a feedback loop.

If dismissal, activation, Flow focus, process liveness, or replay fails, the bridge discards the buffered input and repairs modifier state. It never replays the query into an unrelated window.

## Components

- `StartMenuDetector` identifies the active Start surface by foreground window, shell process, visibility, DWM cloaking, and focus ownership.
- `FlowProcessDetector` watches for the configured Flow process in the current Windows session without launching it.
- `KeyboardHookThread` owns the low-level keyboard hook and foreground WinEvent message loop.
- `StartToFlowCoordinator` manages the `Idle → WaitingForFlow → Flushing/Aborting → Idle` transaction.
- `StartMenuDismissor` closes Start with a tagged Escape event.
- `FlowActivator` sends the configured Flow hotkey.
- `KeyboardReplayer` replays buffered events with a private injection marker.
- `TrayApplicationContext` owns the notification-area lifetime and shutdown sequence.

## Project layout

~~~text
src\StartFlowBridge\
├── Configuration\    Settings loading and validation
├── Coordination\     Transaction state and transition worker
├── Flow\              Flow process, window, and hotkey handling
├── Input\             Keyboard hooks, buffering, replay, and modifiers
├── Native\            Win32 structures, constants, and P/Invoke declarations
├── StartMenu\         Start detection and dismissal
└── Tray\              Notification-area application lifetime

scripts\
├── build.ps1          Build application and tests
├── publish.ps1        Publish unsigned self-contained package
├── publish-signed.ps1 Publish and sign uiAccess package
└── run.ps1            Run with verbose diagnostics

tests\StartFlowBridge.Tests\
└──                    Deterministic unit tests
~~~
