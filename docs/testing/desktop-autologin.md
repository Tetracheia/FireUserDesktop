# Desktop auto-login acceptance

Use a disposable account on an isolated Fire User test backend. Linux requires `libsecret-1.so.0` and a Secret Service provider in the user’s desktop session. Windows uses Credential Manager and macOS uses the login Keychain. The first successful sign-in after upgrading seeds the vault. Normal application exit preserves the session for the next launch.

| Case | Procedure | Expected |
| --- | --- | --- |
| UAT-RESUME-01 Restart | Sign in, quit the desktop app completely, and reopen it against the same test origin. Restart again after a renewal. | The workspace opens without a password prompt when the session is eligible. Each restart exchanges the current refresh token through the existing authenticated server workflow. |
| UAT-RESUME-02 Renewal and rejection | Using an isolated fixture, let the access token approach expiry. Return a temporary error on the first refresh and a successor on the next. Then let the refresh session expire, or revoke the disposable session on the test backend. | While the desktop app runs, scheduled renewal retries temporary failures. Accepted rotation replaces the vault record. The server’s rejection returns the application to sign-in and clears startup state. |
| UAT-RESUME-03 Sign-out, origin and vault failure | Sign out and restart. Sign in again, change to another authorized test origin, and start it. Repeat with the local vault unavailable. | Sign-out clears startup credentials. The second origin receives only its own valid session. When vault storage is unavailable, foreground sign-in and renewal still work for the running process. The settings file contains preferences and at most an opaque vault handle. |

Record the platform, build, case ID and observed outcome with disposable data. Sign out of both test origins, then remove any synthetic keychain entries. The automation uses synthetic refresh tokens, an isolated settings file, and a fake server. Run the Release tests in `Tests/UserIdentityDesktop.Tests.csproj`. Test credentials belong in RAM or the disposable OS vault during a native check.

```mermaid
sequenceDiagram
    actor User
    participant Desktop
    participant Vault as OS credential vault
    participant Server as Fire User

    User->>Desktop: Start desktop app
    Desktop->>Vault: Read refresh value for configured origin and handle
    Vault-->>Desktop: Refresh value if available
    Desktop->>Server: Refresh session over HTTPS
    alt Server accepts
        Server-->>Desktop: New access and refresh values
        Desktop->>Vault: Replace refresh value
        Desktop-->>User: Open workspace
    else Server rejects the refresh session
        Server-->>Desktop: Authentication failure
        Desktop->>Vault: Delete expired credential
        Desktop-->>User: Present sign-in
    end
```

The OS user and the exact HTTPS origin are the persistence boundaries. Application JSON stores the nonsecret handle, the server owns token expiration and replay policy, and future access tokens stay in process memory. The native single-instance service prevents competing desktop processes for the same user from exchanging the same stored refresh token. Verify account/origin separation and sign-out with the credential regression tests. Windows and macOS vault behavior still requires native-device acceptance.

## Verification on 28 November 2026

The Linux Debug build succeeded with zero warnings and errors. The Release suite passed 579 tests with six platform or opt-in cases skipped. All five native checks passed. An isolated D-Bus/Secret Service session verified storage, restart recovery, replacement, and deletion using four separate desktop configuration processes. The smoke fixture used synthetic credentials and a private temporary keyring.

Defensive regressions cover an origin change during a pending response, vault-write failure, legacy plaintext cleanup, temporary renewal failure, and server rejection. The active-account and device-specific acceptance cases remain pending. FreeLLMAPI’s synthetic review timed out. OpenCode’s configured provider route was unavailable. Strix penetration testing was outside the local deterministic verification run, and there is no new Strix report.
