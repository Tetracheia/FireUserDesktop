# Incoming call presentation

Updated 2026-10-23.

Web users with Busy availability hear the existing ringtone while a compact receiving card appears at the middle-right. The workspace stays visible and interactive. The card follows the desktop layout: compressed caller photo (or initials), caller name, call description, green Answer and red Decline. It replaces the generic incoming action toast, so there is one receiving surface. Do Not Disturb retains the compact card without ringing; ordinary Online calls retain their existing full overlay. Answer/Decline and call-end cleanup use the existing actions and authorization.

The native desktop receiving window is vertically centered within the primary screen working area and inset from the right. Placement accounts for display scaling, working-area offsets and updated card height. Entry uses the shared Toast motion, sliding in from the right, and respects reduced motion. It stays non-activating and usable when the main app is minimized.

The call and notification cards are floating Fire User windows. In Linux
Wayland sessions, Fire User selects a reachable XWayland display because
Avalonia's native Wayland window backend cannot position these windows.
On an X11 window backend the cards request their right-edge position before
mapping, skip the taskbar, and request no focus. Where native Wayland is the
only available backend, the compositor decides placement and taskbar entries.
Wayland screen sharing continues to use the consent-based desktop portal.

GNOME Shell displays the tray icon when an AppIndicator host is enabled.
On Arch, the optional `gnome-shell-extension-appindicator` package provides
that host. Without a StatusNotifier host on Linux, closing the main window
minimizes it so the application remains accessible from the desktop shell.

**UAT-DISPLAY-005**. On KDE Plasma or GNOME with XWayland available, sign in with a
synthetic account and close Fire User to the tray. With another application
active, send the account a message and then place a call from a second test
account. Verify both cards appear near the screen's right edge, the active app
keeps focus, and the taskbar gains no item. Decline the test call and verify
the card closes. Record the compositor, monitor layout, desktop scale, and
result. Clear the synthetic messages and test call after collecting evidence.

| Requirement | Evidence |
| --- | --- |
| Busy rings with a compact card and no full overlay | app-call-notifications.spec.ts: `uses the right receiving surface and ringtone for status 3` |
| DND stays silent; Online retains its full receiving overlay | Same test for statuses 4 and 1 |
| Photo/name, direct Answer/Decline, no duplicate generic toast, ended-call cleanup | The same three tests render the actual AppComponent template and invoke its card buttons |
| Native middle-right placement, scaled and negative coordinates | IncomingCallAlertTests.IncomingAlertIsCenteredVerticallyAndInsetFromRightAtDisplayScale |
| One native alert, caller photo, actions and lifecycle | IncomingCallAlertTests.IncomingCall_ShowsOneActionableAlertWithCallerPhoto_WithoutHistoryOrGenericToasts |

Validation: 4 web tests passed and Angular production build passed. Native focused tests: 7 passed. Final full desktop regression: 247 passed, 4 skipped. An initial full run timed out in the pre-existing bounded-shutdown test; the final full rerun passed without changing shutdown code or assertions. git diff --check passed in both workspaces.

Visual checks used a static synthetic rendering extracted from the actual web card markup, component stylesheet and project theme/font tokens, in light/dark mode. Actual Angular action, state and sound-dispatch behavior is covered by the component tests. Native card rendering and placement were exercised headlessly. No live calls or real sound/device capture were used; Windows/macOS native window-manager behavior was not exercised here.

Artifacts: /tmp/fire-busy-artifacts/web-busy-dark.png, /tmp/fire-busy-artifacts/web-busy-light.png, /tmp/fire-busy-artifacts/incoming-call-right-center.png.
Logs: /tmp/fire-busy-web-tests.log, /tmp/fire-busy-web-build.log, /tmp/fire-busy-desktop-tests.log, /tmp/fire-busy-desktop-full-final.log.

Windows x64 and macOS ARM64 managed build checks also passed with zero errors/warnings (`DesignTimeBuild=true`; native packaging/runtime not exercised). Logs: /tmp/fire-busy-win-build.log and /tmp/fire-busy-mac-build.log.
