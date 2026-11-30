# Credential verification — 2026-11-15

Base desktop commit: `a74a5be4c2fce23c10cf377d996f423eadca84d3`; remediation is an uncommitted working-tree change on `codex/security-assessment-2026-11-15`. Linux, .NET SDK `10.0.113`, xUnit v3 `3.2.2`; no deployment or real credentials used.

| Finding | Evidence and disposition |
| --- | --- |
| FUD-SEC-001: plaintext refresh persistence | Original `ConfigurationService.Save` serialized `SavedRefreshToken`. Fixed with JSON exclusion, transient setter and sanitized atomic startup replacement. SEC-DESK-001 regression passed. Prior copies/backups cannot be erased by this change. |
| FUD-SEC-002: insecure origins/credential origin transfer | Original setter/load accepted remote HTTP and retained credentials through selection changes; AuthService used the current configured address. Fixed by canonical HTTPS validation, origin binding, no automatic redirects in default transports, and refusal of stale-origin responses. SEC-DESK-002/003 passed. Arbitrary user-selected HTTPS servers remain an explicit trust choice. |
| FUD-SEC-003: stale authentication/logout responses | Original success paths could restore a session after logout; old logout cleared state after awaiting its response. Fixed using a session lock/generation and clearing local state before remote revocation. SEC-DESK-004 passed. |

Deterministic evidence: all **20** cases passed in the isolated harness referencing the actual modified Data/Core projects. The reusable offline regression launcher also executed all 20 successfully. A control run against original Auth/Configuration source failed all 20 cases; only an internal configuration-path constructor seam was added to that original source to isolate filesystem access. This was an explicit behavior control, not a production exploit. The final post-review test/scan status is maintained in [handover verification](../handover/verification.md).

Final Codex follow-up: public access/refresh getters now refuse a mismatched current origin. The user/chat/meeting SignalR callbacks use an added, fail-closed origin-bound credential overload, preventing a surviving old connection from fetching the new server's credential. A twenty-first synthetic case (`Auth_OldConnectionCannotObtainNewOriginsCredential`) passed with the other twenty. Actual hub reconnection and the broadened final Strix retest remain unexecuted/pending; these changes remain a draft, not closed production findings.

Retests `desktop-credentials_3ee0` and `desktop-credentials_1fd6` completed after successive local refinements without filed findings. They remain source-only, and some have coverage-ledger gaps. The latest completed three-file report is under `/tmp/fireuser-credential-review-r7his9jt/strix_runs/desktop-credentials_1fd6/`; it precedes the seven-file SignalR follow-up. No generated statement about test execution, SecureString necessity or zeroization was accepted without actual evidence.

Initial Strix: `1.7.1`, sandbox `1.4.1`, deep source-only run `desktop_e37e`, configured `openai/auto` (underlying model not exposed), bounded 18 turns/5 minutes. It identified the two configuration paths; no runtime exploit was executed. Raw report contains path/wording inaccuracies and is not authoritative.

Retest `desktop-credentials_d65d`: completed, configured `openai/nemotron-3.5-lightning-30b-a3b`; six source surfaces, no filed vulnerability. **Rejected report claims:** tests were not executed in the sandbox (history contains only file reads); origin changes do not themselves revoke server sessions; a new login after logout is allowed. Local TRX files, rather than generated prose, establish executed tests. Codex subsequently tightened `IsAuthenticated` to include origin matching and requested a final source retest.

Source-only reports do not establish production exploit closure, Windows/macOS/native correctness or exhaustive security. Full desktop build/test is blocked by missing Linux X11/XTest development dependencies and a stale CMake path `/tmp/fireuser-native-dev-root/usr/include`. The focused harness intentionally excludes that unrelated media build; it does not replace its acceptance gate. Human UAT and runtime penetration coverage remain incomplete.

## Linux display backend (2026-11-29)

Display initialization uses Avalonia's shipped fallback. Wayland capture and
input still depend on the selected portal session and its permissions. The
no-X11 native build runs `bridge_abi_lifecycle` to verify unsupported bounds and
input, no keyboard capture handle, and safe cleanup. See
[verification](../handover/verification.md#linux-display-verification-2026-11-29).
The build change adds no remote entry point or consent bypass. Strix and new
runtime penetration scripts are not applicable to this change. The real portal
permission dialog and compositor revocation remain manual acceptance cases.
