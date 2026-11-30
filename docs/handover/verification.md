# Verification — 2026-11-15

Run from the desktop repository using absolute paths substituted for the placeholders:

```sh
python3 tests/security/run-credential-regressions.py --project-root "$PWD" --results-directory /absolute/private/artifacts/desktop-credentials
python3 tests/security/run-strix-credential-review.py --project-root "$PWD" --config /absolute/private/strix-task-config.json
```

The first command generates a temporary data-layer test project using the repository's existing package versions and restores from the existing package cache only. It tests the real modified Data/Core projects and checked-in fixture; it does not build or validate native media. The results directory receives `desktop-credentials.trx`; zero discovered tests fail the launcher. Missing cached packages must be resolved through normal approved dependency setup, not treated as passed coverage.

Executed:

- Data-layer Release build: passed, no warnings/errors at that check.
- Final Service-project Release build after the SignalR caller updates: passed, 0 warnings/errors. This builds the changed Core/Data/Service assemblies without substituting for the native application build.
- Final reusable offline credential launcher: **21 passed**, no skips, including bound public getters and old-connection/new-origin refusal. Earlier original-source control: **20 failed**, as expected; the twenty-first reconnect case was added afterwards. The internal path-constructor seam was the only change to original configuration behavior for that control.
- Both Python launchers: syntax parsed; foreign target `/tmp` rejected before scan/test/output creation.
- Strix initial/retest and report limitations: [security results](../security/test-results.md). Three-file retests completed through public-getter hardening; the final seven-file SignalR follow-up retest is **pending** because the owner requires integration failures resolved before continuation and OpenCode free routes are exhausted/unavailable.
- Full repository test command was attempted; native CMake generation failed because cached X11 include/library paths point to a missing temporary developer root, and system X11/XTest development packages are absent. No native checks were bypassed or declared passed.

Blocked/unexecuted: final OpenCode source review, final SignalR Strix follow-up, full desktop build/test; Windows/macOS, real devices/media/input; human UAT; real two-origin/two-account permission/tenant matrix; production exploit reproduction/retest, load/DoS monitoring and recovery. OpenCode's advertised zero-cost built-in route returned “Free usage limit reached”; gateway routes returned stream/context/cooldown failures. No paid route or quota bypass was enabled. Diagram sources were manually inspected; Mermaid/PlantUML renderers were unavailable. No full-project handover or exhaustive security acceptance is claimed.

Raw execution artifacts for this session are under `/tmp/fireuser-security-preflight-fyh9qfjk/`, including `final-script-results/desktop-credentials.trx`, `baseline-control/results/baseline-control.trx`, original delegated reviews and source-scan run metadata. Temporary paths are local evidence references, not durable committed artifacts or secrets to publish. Preserve only sanitized summaries in version control.

## Linux display verification (2026-11-29)

- Fedora 45 KDE, .NET SDK 10.0.113, Avalonia 12.1.2. Release built without
  X11 development packages. Native CTest passed 4/4, including the unsupported
  input ABI checks. The bridge had no direct X11, XTest, or XCB linkage.
- With the signed Fedora development packages extracted to a temporary
  directory, the X11-enabled native build passed 5/5 CTests, including keyboard
  usage mapping. X11, XTest, and XCB linkage was present. The private Xvfb
  keyboard capture test requires `xvfb-run`, which was unavailable.
- The Release managed suite passed 581 tests with six skipped and none failed.
- Startup smoke passed without `DISPLAY` and created a Wayland `xdg_surface`.
  An invalid Wayland display and an explicitly forced X11 run both opened a
  window without a Wayland surface. Each launch used a disposable profile.
  Live call/portal approval, compositor revocation, and Windows/macOS runs are
  pending. See [acceptance cases](../testing/user-acceptance-tests.md#linux-display-selection).
- Strix was not applicable to display selection and disabling unavailable
  native input. FreeLLMAPI's bounded test-plan review timed out. OpenCode could
  not find either of the required DeepSeek provider routes. Local source review,
  native and managed tests, and startup smoke were completed.

## Plasma floating alerts (2026-11-30)

- Fedora KDE, with the main window hidden and a different app active: the
  synthetic message and incoming call used XWayland and appeared 16 and 20
  pixels from the right working-area edge, respectively. Both set
  `_NET_WM_STATE_SKIP_TASKBAR`. The active X11 window ID stayed the same.
- With an unreachable X11 display in the same session, startup recovered to
  native Wayland and created a Wayland `xdg_surface`.
- Release alert, microphone join and toast tests passed 23/23. Native
  CTest passed 4/4. No live accounts, call signaling, or screen capture were
  used in the desktop probe. See [UAT-DISPLAY-005](../incoming-call-presentation.md).
