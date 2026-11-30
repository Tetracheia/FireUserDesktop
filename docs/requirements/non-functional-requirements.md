# Desktop credential security constraints

| ID | Constraint and verification |
| --- | --- |
| NFR-SEC-001 | No password, access token or refresh token in settings JSON, test artifacts from real accounts, source-control additions or delegated prompts. Unix configuration directories/files use owner-only modes. Windows uses normal profile ACL inheritance; no Windows credential-vault claim is made. |
| NFR-SEC-002 | Preserve existing public method signatures, serialized non-secret preference names, rotating successor credentials, queued-request account checks and streamed attachments. Add an origin-bound credential overload with a deny-by-default interface implementation for hub callers. No added application dependency or cryptographic scheme. |
| NFR-SEC-003 | Serialize local session transitions while allowing logout to clear local state before its network response. Tests use controlled completions, not timing sleeps. |
| NFR-SEC-004 | Security tooling uses synthetic fixtures, explicit repository targets, offline package restoration, time limits and an internal source-scan network. Strix receives disposable copies, not deployment settings or account credentials. |

Performance/availability targets: **TBD**, no new product SLA established. Accessibility, localization, native media and platform support: **reviewed unchanged** in this data-layer patch; physical-device and non-Linux validation remain unexecuted. Memory-only storage does not protect against process inspection or host compromise; previously copied files/backups cannot be recalled.

## Linux native build

- **NFR-DESK-DISPLAY-001** The native bridge builds without X11, XTest, or XCB
  development packages. Its existing ABI reports native desktop input as
  unavailable in that build. Builds with the full development packages retain
  the X11 input provider.
