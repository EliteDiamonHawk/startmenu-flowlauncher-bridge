# Build and publishing

## Prerequisites

Source builds require the .NET 10 SDK.

Signed publishing also requires the Microsoft Windows SDK. The signed workflow uses:

- `signtool.exe` to sign and verify the executable
- `mt.exe` to inspect the embedded application manifest

The normal runtime does not require administrator privileges. The signed workflow requests administrator access because it creates or reuses a machine-local development certificate and trusts that certificate in the Local Machine root store.

## Build and run

Run these commands from the repository root:

~~~powershell
.\scripts\build.ps1
.\scripts\run.ps1
~~~

`build.ps1` builds the application and deterministic test executable. `run.ps1` starts the tray application with verbose diagnostics.

Run the tests directly with:

~~~powershell
dotnet run --project tests\StartFlowBridge.Tests\StartFlowBridge.Tests.csproj
~~~

## Standard publish

~~~powershell
.\scripts\publish.ps1
~~~

The standard workflow creates a self-contained Windows x64 package:

~~~text
artifacts\publish\win-x64\
├── StartFlowBridge.exe
└── appsettings.json
~~~

The executable is:

~~~text
artifacts\publish\win-x64\StartFlowBridge.exe
~~~

This package does not request `uiAccess` and supports normal same-integrity operation.

## Signed `uiAccess` publish

~~~powershell
.\scripts\publish-signed.ps1
~~~

The script:

1. Requests administrator access through UAC when needed.
2. Creates or reuses the machine-local `StartFlowBridge Development Code Signing` certificate.
3. Trusts that certificate in the Local Machine root store.
4. Publishes with a temporary manifest containing `level="asInvoker" uiAccess="true"`.
5. Signs `StartFlowBridge.exe` with the Microsoft Windows SDK signing tools.
6. Verifies the Authenticode signature and embedded manifest.

The default output is:

~~~text
artifacts\publish-signed\win-x64\
├── StartFlowBridge.exe
└── appsettings.json
~~~

The executable is:

~~~text
artifacts\publish-signed\win-x64\StartFlowBridge.exe
~~~

The script leaves the package in that directory. Move the entire folder to a secure local installation directory, such as `C:\Program Files\StartFlowBridge`, before launching it if you need Windows to honor `uiAccess`.

You can choose another output directory:

~~~powershell
.\scripts\publish-signed.ps1 -OutputPath C:\Temp\StartFlowBridge-signed
~~~

The development certificate supports testing on the current machine. Use a trusted production code-signing certificate to distribute the application to other machines.

The script signs the executable only. The adjacent `appsettings.json` remains editable without invalidating the executable signature. Changing the executable after signing invalidates its signature.

## Signing tool path

The script searches the Windows 10 SDK installation for the x64 Microsoft `signtool.exe` and `mt.exe`. Pass `-SignToolPath` when the signing tool is installed in a nonstandard location:

~~~powershell
.\scripts\publish-signed.ps1 -SignToolPath 'D:\Windows Kits\10\bin\x64\signtool.exe'
~~~

`mt.exe` still needs to be available in the Windows SDK installation.

## Deployment boundary

The signed publishing script does not move, install, or register the application. The developer controls the secure installation directory and any startup integration.

Windows requires a trusted Authenticode signature and a protected local installation directory before it grants `uiAccess`.
