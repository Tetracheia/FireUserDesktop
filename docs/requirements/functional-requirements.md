# Desktop credential security requirements

Scope: the 2026-11-15 credential remediation. Other desktop features were not re-specified.

| ID | Requirement |
| --- | --- |
| FR-SEC-001 | Accept only an absolute HTTPS backend origin, without user information, a non-root path, query or fragment. Canonical equivalents retain the current session; a different origin cannot receive its credentials. |
| FR-SEC-002 | Keep refresh credentials in process memory, exclude them from configuration serialization, and remove the legacy JSON field before making a loaded configuration usable. Preserve email/theme preferences. A new process requires sign-in. |
| FR-SEC-003 | Refuse credentials and successful in-flight authentication responses belonging to an older session or another origin. Bind each SignalR credential callback to its connection's captured origin, including after a newer login elsewhere. Local logout clears state before awaiting remote revocation; its late response cannot clear a newer login. |
| FR-SEC-004 | Configuration persistence replaces the file atomically. Malformed/unreadable configuration or failed cleanup must fail visibly rather than silently enable an insecure session or overwrite unreadable settings. |

An invalid legacy origin falls back to the existing HTTPS default, with no restored refresh credential. This is not a migration of sessions to another server. Changing origins does not itself revoke the old session on its server; logout attempts revocation at the original origin. See [traceability](traceability-matrix.md).

## Linux window backend

- **FR-DESK-DISPLAY-001** In a Linux Wayland session, use XWayland for app
  windows when reachable so floating cards can appear at the screen's right
  edge without a taskbar entry. Use native Wayland when it is the only
  available backend, or X11 when the operator sets `FIREUSER_FORCE_X11=1`.
  Keep screen sharing and input on their existing session-specific permission paths.
