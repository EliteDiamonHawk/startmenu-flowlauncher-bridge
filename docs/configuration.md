# Configuration

Edit `appsettings.json` beside the executable:

~~~json
{
  "FlowProcessName": "Flow.Launcher.exe",
  "FlowHotkey": "Alt+Space",
  "FlowShowTimeoutMs": 2000,
  "StartDismissTimeoutMs": 250,
  "MaxBufferedEvents": 128,
  "EnableLegacyShellExperienceHostFallback": true
}
~~~

## Settings

- `FlowProcessName`: process name used to find Flow Launcher. The loader accepts the executable name with or without `.exe`.
- `FlowHotkey`: key combination that opens Flow Launcher.
- `FlowShowTimeoutMs`: maximum time to wait for Flow to become visible and foreground. The loader clamps this value to 250–3000 milliseconds.
- `StartDismissTimeoutMs`: maximum time to wait for Start to close. The loader clamps this value to 100–1000 milliseconds.
- `MaxBufferedEvents`: maximum number of keyboard events held during a transition. The loader clamps this value to 1–4096.
- `EnableLegacyShellExperienceHostFallback`: also recognize the legacy `ShellExperienceHost` process when detecting Start.

The loader validates the process name and hotkey at startup. An invalid configuration stops the application before it installs the keyboard hooks.

Changing `appsettings.json` does not invalidate the executable signature. Changing the executable after signing does invalidate it.
