# Code guide

Actual stack: Avalonia `12.1.2`, .NET `10`, CommunityToolkit MVVM; tests use xUnit v3.

| Module | Responsibility / review scope |
| --- | --- |
| `Core/Abstractions/ServiceContracts.cs` | Existing signatures retained; added origin-bound credential overload defaults to null for implementations that do not support it. |
| `Data/ConfigurationService.cs` | Persistent server/email/theme preferences and a nonsecret session handle; canonical HTTPS origin; credential lookup and replacement; legacy plaintext cleanup; atomic settings replacement. |
| `Data/AuthService.cs` | Native login/rotating refresh; original-server revocation; origin-bound credential retrieval; serialized local state transitions and generation checks against delayed replies. Existing semaphore serializes refresh attempts. Default HTTP transport refuses redirects and keeps normal certificate validation. |
| `Data/QueuedAuthenticatedHandler.cs` | Existing per-account queue and fresh credential checks, unchanged. It still refuses stale account/server actions. |
| `Service/UserService.cs`, `ChatService.cs`, `CollaborationApi.MeetingRealtime.cs` | User/chat/meeting hub credential callbacks now capture the connection's server and use the bound overload; an old reconnect cannot obtain a different server's new token. |
| `ViewModels/LoginViewModel.cs` | Existing sign-in form persists selected origin before calling authentication; validation errors propagate through its existing error display. Unchanged. |
| `Data/RefreshCredentialStore.cs` | Windows Credential Manager, macOS login Keychain, and Linux Secret Service adapters. |
| `ViewModels/MainViewModel.cs` | Attempts startup refresh before showing the sign-in form. Returns to sign-in when the authentication service ends the session. |
| `Tests/DesktopCredentialSecurityTests.cs` | Temporary settings fixtures and synthetic HTTP handlers; controlled response ordering; no real account/network/device access. |
| `tests/security/` | Scope-checked regression and bounded source-review launchers. |

The backend issues and validates credentials/roles; parsing JWT claims here supplies local display state, not server authorization. A configuration origin change clears its transient saved refresh value; in-memory old tokens cannot authorize at the new origin, and local authentication reports false. Logout can revoke only the captured original server session and is best effort; a network failure does not restore local credentials. Generations prevent already-started old operations from restoring local state. No SQL transaction/schema or end-to-end chat encryption format changes.

Desktop startup restores only the refresh token through the current user’s OS credential store. Access tokens stay in memory. The app hashes the exact HTTPS origin and a random settings handle into the vault key. It replaces an existing vault item after each successful rotation. Sign-out and a server rejection invalidate the settings handle and remove the vault item. See [desktop auto-login acceptance](../testing/desktop-autologin.md) for platform prerequisites and verification.

## Password recovery handoff

`LoginView` uses the platform hyperlink control. `LoginViewModel.PasswordRecoveryUri` resolves the fixed `/account/forgot-password` path using the entered HTTPS origin. The shared `Core.ServerOrigin` validator also supplies the existing configuration validation. Launching recovery leaves the account configuration and credentials untouched. The backend browser owns the rest of the workflow. The desktop credential tests check the destination and reject invalid origins before any launch.

## VS Code build

The default task in `.vscode/tasks.json` runs the desktop Debug project build from the workspace root. The project file builds and tests the native bridge before packaging its runtime files with the managed application. CMake Tools points at `Native`; its configure-on-open option is disabled so it does not bypass the project’s pinned SDK setup.

To verify the build, open the desktop folder and run **Build Fire User Connect**. The task must finish successfully and produce `bin/Debug/net10.0/Fire User Connect.dll`. The Release test project includes credential, password recovery and workspace regressions. Both commands use the platform prerequisites in the [README](../../README.md).

## Linux display backend

`Program.BuildAvaloniaApp` configures the existing platform backend before
applying Avalonia's `UseWaylandWithFallback`. The pinned `Avalonia.Wayland`
package initializes Wayland and handles the fallback to X11. The X11 window
override does not change `ScreenSources.IsWayland`, which routes screen capture
and approved input through the compositor portals on a Wayland session.

On Plasma, `Program` probes the XWayland display before selecting it. An
unavailable display leaves native Wayland eligible. The notification and
incoming-call windows keep their original cards and set their working-area
position before showing.

`Native/CMakeLists.txt` includes the X11 host input and native shortcut
providers only when the X11, XTest, and XCB development files are available.
Otherwise `desktop_input_unavailable.cpp` keeps the ABI and reports input
unavailable. X11 screen viewing/capture still uses the existing X11 runtime
libraries, and portal input is managed by `ScreenCastPortal`.
