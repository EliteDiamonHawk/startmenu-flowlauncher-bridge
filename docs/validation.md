# Validation

Run the bridge and Flow Launcher in the same interactive desktop session.

## Automated tests

Run the deterministic test executable:

~~~powershell
dotnet run --project tests\StartFlowBridge.Tests\StartFlowBridge.Tests.csproj
~~~

The test project covers hotkey parsing, typing-trigger classification, modifier tracking, keyboard buffering, coordinator transitions, successful replay, and timeout cleanup.

## Manual checks

1. Close Flow, open Start, and type `abc`. Windows Search should receive the input unchanged.
2. Start Flow, open Start, and type a query. Flow should become foreground and receive the query.
3. Run the signed executable from the developer-selected secure location, focus Task Manager, open Start, and type a query. Flow should open and receive the query.
4. Type immediately after pressing Win. Hold a key to test repeat handling.
5. Test Shift capitalization and punctuation.
6. Verify Ctrl, Alt, and Windows shortcuts pass through unchanged.
7. Exit Flow during a transition. The bridge should return to idle without stuck modifiers.
8. Bring another application to the foreground during a transition. The bridge should discard the buffer rather than type into that application.
9. Type normally while Flow is already foreground. The bridge should not interfere.
10. Stop the bridge and confirm that it removes its hooks and clears its in-memory buffer.

## Signed-package checks

After running `scripts\publish-signed.ps1`:

1. Confirm `StartFlowBridge.exe` exists in the printed output directory.
2. Confirm the script reports successful Authenticode verification.
3. Confirm the script reports successful embedded-manifest verification.
4. Move the complete output folder to a secure local installation directory.
5. Launch that moved copy and repeat the Task Manager foreground test.
