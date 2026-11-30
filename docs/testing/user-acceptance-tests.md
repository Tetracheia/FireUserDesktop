# Credential acceptance scripts

These human workflows are **prepared, not executed**. Use a disposable OS profile, a staging identity server, synthetic accounts, and two independently controlled HTTPS origins. Do not inspect/export a real account's settings during testing. Build/runtime prerequisites and exact automated command are in [verification](../handover/verification.md).

For every case record build/commit, OS, actor, fixture IDs, steps completed, observed result, pass/fail and sanitized evidence location. Account role is an ordinary active user unless specified; server authorization is unchanged.

| ID / requirement | Steps and inputs | Observable pass criterion | Cleanup / evidence |
| --- | --- | --- | --- |
| UAT-SEC-001 / FR-SEC-002 | Sign in to staging with a synthetic account; change theme; exit and restart. Inspect settings through the disposable profile only. | Initial sign-in works; JSON contains neither refresh field nor credential; theme/email persist; restart asks for sign-in. | Sign out; delete only disposable profile after evidence collection. Pending human evidence. |
| UAT-SEC-002 / FR-SEC-001 | On sign-in, try `http://example.invalid`, `https://user:pass@example.invalid`, then a valid staging HTTPS origin. | Invalid inputs show validation failure without changing previous settings or making a login request; valid origin permits sign-in. | Restore fixture origin. Pending human evidence. |
| UAT-SEC-003 / FR-SEC-001,003 | With a synthetic session on origin A, exercise the automated origin-switch scenario for controlled origin B. | B receives no old credential; pending A successor is refused after selection changes. Backend state is not claimed inspected by the unit fixture. | Revoke fixture session at A; reset both staging accounts. Automated synthetic handler evidence available; human two-server capture pending. |
| UAT-SEC-004 / FR-SEC-003 | Use a controlled delayed refresh/login response, sign out, release response. Separately delay logout, sign in again, then release old logout. Try invalid-password and inactive-account sign-in on staging. | Old success cannot restore logout; late logout cannot clear new login. Denied server sign-in never grants a new session; normal retry recovers. | Revoke all synthetic sessions. Race cases automated; denied-account/human flows pending. |
| UAT-SEC-005 / FR-SEC-004 | In disposable profile only, back up fixture settings, supply malformed JSON, start application, then restore valid fixture settings. Also deny fixture-file replacement. | Configuration fails visibly without overwriting malformed bytes or restoring a secret; repaired settings permit a fresh sign-in. | Restore permissions/settings, remove only fixture backups. Malformed case automated; UI/unwritable-file behavior pending. |

UI accessibility, Windows/macOS behavior and native device flows are reviewed unchanged in scope and remain manual/unexecuted. No latency target was established. Automated cases do not constitute human UAT acceptance.

## Linux display selection

Use a disposable Linux user profile with no existing Fire User process. See
the [Linux prerequisites](../../README.md#build-and-run). Run from the repository.
Record OS/compositor, revision, build output, exit code, and whether the window
opened. Remove only the disposable profile after collecting evidence.

| Case | Steps | Pass criteria |
| --- | --- | --- |
| UAT-DISPLAY-001 / FR-DESK-DISPLAY-001 | In a Wayland session run `env -u DISPLAY WAYLAND_DEBUG=client dotnet run --project UserIdentityDesktop.csproj -c Release -- --startup-smoke-test`. | The window opens, the log shows an `xdg_surface` request, and the process exits normally. |
| UAT-DISPLAY-002 / FR-DESK-DISPLAY-001 | With working X11/XWayland, pass a nonexistent `WAYLAND_DISPLAY` to the same command and keep `DISPLAY` set. Repeat with a valid Wayland display and `FIREUSER_FORCE_X11=1`. | Both runs open a window and exit normally using X11. |
| UAT-DISPLAY-003 / FR-DESK-DISPLAY-001 | On Wayland, use a synthetic account in a test call. Deny the system chooser, retry and approve, then revoke from the compositor. Repeat with the X11 window override. | Denial starts no share, retry shares only the selected source, and revocation stops sharing. XWayland never replaces the portal path. |
| UAT-DISPLAY-004 / NFR-DESK-DISPLAY-001 | Build with `dotnet build UserIdentityDesktop.csproj -c Release` on a Linux build image without the X11 development packages. Repeat on a build image with all three packages. | Both builds pass native CTest. The first passes the ABI checks for unavailable native input. The second logs `X11 remote input enabled` and passes keyboard usage mapping. |
