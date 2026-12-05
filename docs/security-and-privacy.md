# Security and privacy

## UIPI and `uiAccess`

The bridge activates Flow with `SendInput`; it does not call `SetForegroundWindow` or target a Flow window directly.

When Task Manager, or another elevated window, has focus before you open Start, closing Start can restore that window as the foreground window. The bridge then injects Flow's hotkey into the current input stream while the elevated window owns focus. UIPI can block lower-integrity injected input.

The signed workflow embeds:

~~~xml
<requestedExecutionLevel level="asInvoker" uiAccess="true" />
~~~

`asInvoker` keeps the application at the user's normal execution level. `uiAccess` does not replace code signing or secure installation. Windows requires the executable to have a trusted Authenticode signature and to run from a protected local directory before it grants UI access.

## Fallback behavior

- If Flow is not running, Start typing passes through to Windows Search.
- If Start dismissal fails, the bridge discards the transaction.
- If Flow activation fails, the bridge discards the buffered input.
- If Flow does not become the visible foreground window before the timeout, the bridge discards the buffered input.
- If another application takes the foreground during replay, the bridge stops and discards the remaining buffer.
- Ctrl, Alt, and Windows combinations pass through without starting a redirect transaction.

## Input handling

The bridge keeps captured keyboard events only in memory. It clears the buffer after successful replay, timeout, abort, or shutdown.

The keyboard hook ignores injected events carrying the bridge's private marker. That prevents the bridge's own Escape, Flow hotkey, replay, and modifier-repair events from entering a second transaction.

The buffer has a configurable upper bound. An overflow aborts the transaction and discards the captured events.

## Logging

Start the bridge with `--verbose` to see timestamped diagnostics. `scripts\run.ps1` passes this flag automatically.

Verbose logs report:

- Start showing and hiding
- Flow process detection
- Transaction state and duration
- Start dismissal and Flow activation results
- Replay and abort outcomes

The bridge does not log key codes, characters, scan codes, or search terms.
