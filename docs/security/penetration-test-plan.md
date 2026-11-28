# Desktop credential security plan

Scope: configuration and authentication in `Data`, their callers in `LoginViewModel`/`MainViewModel`, and the synthetic credential tests. Other native/media, remote-control, device and legacy modules are not accepted by this focused remediation.

Assets: passwords in transit, rotating access/refresh credentials, account identity, preference files and session state. Threat actors: a passive network observer when an insecure origin is selected; an actor able to read a copied settings file; and stale asynchronous responses crossing logout/server-selection boundaries. Full same-user process control, administrator/root compromise and prior backups remain outside the protection claim.

| Case | Boundary / abuse | Control and acceptance | Mapping |
| --- | --- | --- | --- |
| SEC-DESK-001 | Persistent settings expose refresh credentials | No new JSON secret; legacy field removed before usable construction; restart has no refresh credential | FR-SEC-002, CWE-312 |
| SEC-DESK-002 | HTTP or malformed origin receives a password/token | HTTPS authority validation before settings mutation; invalid input leaves protected state unchanged | FR-SEC-001, CWE-319 |
| SEC-DESK-003 | Origin B receives origin A credentials, accepts its late successor, or an old hub requests a new server's token | Captured origin, bound public credential getters and connection callbacks; logout targets A | FR-SEC-003, CWE-863 |
| SEC-DESK-004 | Delayed authentication restores logout; old logout erases new login | Serialized state transitions and session generations; deterministic controlled completions | FR-SEC-003, CWE-362 |
| SEC-DESK-005 | Failed settings read/cleanup silently enables insecure fallback | Malformed settings fail without overwrite; atomic sanitized replacement; errors propagate | FR-SEC-004 |

Run the [regression launcher](../../tests/security/run-credential-regressions.py) with explicit repository/results paths. It uses existing cached packages, temporary files and synthetic HTTP handlers, never a real account/server. A missing package or failed/zero-test run fails the launcher.

Run the [Strix launcher](../../tests/security/run-strix-credential-review.py) with explicit repository and private provider config paths. It copies seven known source/test/contract/caller files, refuses foreign repository targets, creates an internal Podman network, sets 2 GiB/2 CPUs/256 PIDs, deep mode, 18 turns **per agent**, and a six-minute process limit. A single root is instructed; this is not a hard global token/spending cap. Use only a verified existing free route or separately authorized budget. No provider config is mounted into the source target. SELinux relabeling affects the copy only. Cleanup removes only containers on this invocation's randomly named network, then the network. Reports remain outside Git.

Stop on failed isolation, changed snapshot files, model/provider failure, budget/turn/time truncation or out-of-scope behavior. Runtime/load tests require a separately scoped disposable environment, synthetic role/account matrix, monitoring and recovery. No production DoS, account takeover, persistence, data extraction or native OS-input testing is performed by these scripts. The backend must independently enforce roles/ownership; a desktop/UI role flag is not authorization.
