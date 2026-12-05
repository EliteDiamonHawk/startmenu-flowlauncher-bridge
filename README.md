# StartFlowBridge

StartFlowBridge redirects text typed into the Windows Start menu to an already-running Flow Launcher instance.

The app runs in the notification area. When Start is the active shell surface and Flow Launcher is running, the bridge buffers the first printable key, closes Start, opens Flow with its configured hotkey, and replays the input after Flow becomes the foreground window.

The bridge keeps the transaction narrow. If it cannot prove that the target is safe, it leaves keyboard input alone or discards the in-memory buffer. It never launches Flow Launcher.

## Quick start

Build and run from the repository root:

~~~powershell
.\scripts\build.ps1
.\scripts\run.ps1
~~~

Run the deterministic tests:

~~~powershell
dotnet run --project tests\StartFlowBridge.Tests\StartFlowBridge.Tests.csproj
~~~

Publish a standard self-contained package:

~~~powershell
.\scripts\publish.ps1
~~~

Publish a signed package with a `uiAccess` manifest:

~~~powershell
.\scripts\publish-signed.ps1
~~~

The signed workflow requests administrator access, creates or reuses a machine-local development signing certificate, signs the executable, and verifies the result. It does not move the output. See [Build and publishing](docs/build-and-publish.md) for the output paths and secure-installation requirements.

## Requirements

- Windows 10 or Windows 11 with an interactive desktop session
- .NET 10 SDK for source builds
- Flow Launcher already running when you use the redirect
- Microsoft Windows SDK for signed publishing

The normal runtime does not require administrator privileges. The signed publishing script requests administrator access because it manages a machine-local development certificate.

## Documentation

- [Build and publishing](docs/build-and-publish.md)
- [Configuration](docs/configuration.md)
- [Architecture](docs/architecture.md)
- [Security and privacy](docs/security-and-privacy.md)
- [Validation](docs/validation.md)

The application has no main window, auto-start entry, or installer. Use the notification-area icon to view status or exit the bridge.
