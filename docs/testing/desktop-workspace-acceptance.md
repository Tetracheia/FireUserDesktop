# Desktop workspace acceptance

Use an isolated Fire User test environment with a disposable member account, two conversations, one unread notification, and one missed call. Start the Avalonia desktop client and the Angular client for the same environment. Record the desktop build, OS, scale, viewport, theme, locale, case ID and capture. Pass a case only when its observable outcomes hold. Sign out and clear the test account’s generated activity after testing.

| Case | Actor and steps | Expected result |
| --- | --- | --- |
| DW-01 Workspace navigation | Sign in as the member. At 1280 × 820 and 800 × 820, go through Chat, Call Logs, Meetings, Calendar, Announcements, Notifications and Settings. In Calendar, open each of its three views. Compare the destinations and visual hierarchy with the Angular workspace. | Each destination has one visible selection control in the rail. Calendar keeps its own view switcher below the heading. Page titles, spacing and actions share the Fire User theme and remain usable at both sizes. The missed-call count remains legible with the rail collapsed. |
| DW-02 Button states and motion | Move the pointer through the rail and away. Use Tab to focus a rail item and Enter to activate it, then continue out of the rail. Repeat in both themes and with Reduce motion selected. | Idle rail buttons have no rectangular outlines. The selected item uses an ember tint and the focused item has a distinct ring. The rail reveals its labels on hover or focus. Reduced motion removes the rail transition. The rail displays counts against the matching destinations in both collapsed and expanded states. |
| DW-03 Shared actions | From Calendar, search for the second test user and select the result. Open Notifications and Chat from the rail. Receive a workplace notification and a message while Calendar is open, then read both. Open My Profile and Appearance from the global account menu from another page. Try a search with no matches. Sign out and sign in again. | Search selects the intended conversation, rail actions open their destination, Chat counts unread conversations and Notifications counts unread workplace items. Both badges clear as their items are read, and My Profile opens the signed-in user’s profile. Appearance follows the existing account setting workflow. Empty search does not change the selected conversation. The guest screen hides member controls and member navigation returns after sign-in. |
| DW-04 Owned windows and locale | Open a meeting form and review its labels and primary action. Cancel without saving, open it again, try an invalid required value and then correct it. Inspect Call, Message Details and Screen Share Picker with synthetic data. Repeat rail and header checks using Arabic. | Shared heading and action hierarchy carries into owned windows. Validation is legible and focus remains visible. Cancel leaves the server data unchanged. Arabic follows the locale’s reading direction and preserves accessible names. |

Run the automated desktop workspace cases from the desktop root with the .NET 10 SDK and the native build prerequisites in [the project guide](../../AGENTS.md).

```bash
dotnet test Tests/UserIdentityDesktop.Tests.csproj -c Release --filter 'FullyQualifiedName~DesktopWorkspaceRefinementTests|FullyQualifiedName~WorkspaceTests'
```

Set `FIREUSER_TEST_ARTIFACTS` to an empty local directory to save PNG captures. The tests create synthetic identities and substitute collaboration services. The manual steps require the supported desktop clients and a configured test backend.

## Implementation and traceability

| Requirement | Observable behavior | Acceptance |
| --- | --- | --- |
| FR-DESKTOP-NAV | The workspace rail opens each destination. The header hosts people search and account actions. | DW-01, DW-03 |
| FR-DESKTOP-UNREAD | The rail shows unread conversations and workplace notifications, refreshes through existing events and hides zero counts. | DW-03 |
| NFR-DESKTOP-PRESENTATION | Navigation and owned windows remain legible in both themes and at compact and wide sizes. Keyboard focus is visible and reduced motion is respected. | DW-01, DW-02, DW-04 |

DW-01 and DW-02 cover themed navigation, responsive layout and keyboard/reduced-motion presentation. `WorkspaceView.axaml` and `WorkspaceView.axaml.cs` keep selection in `WorkspaceViewModel.SelectedWorkspaceTab` and use the rail’s pointer and focus state to reveal labels. Shared Avalonia resources in `Styles/Experience.axaml` and `Styles/InteractionMotion.axaml` supply the header spacing, account button shape and keyboard focus ring. `DesktopWorkspaceRefinementTests` checks the rail, shared headings and the shell at both widths.

DW-03 covers existing account, people-search and navigation workflows. `MainWindow.axaml` hosts the header, which is visible for the signed-in workspace. `MainWindow.axaml.cs` opens the existing account menu in `ChatView.axaml.cs`. The workspace regression tests exercise the rail, unread counts, search selection and account menu without contacting a backend. DW-04 uses the existing form validation and native call and screen-share workflows. Their corresponding view tests cover layout and command wiring.

The functional requirements and presentation criteria are updated here. The conceptual schema, service sequence, use cases and penetration scripts were reviewed unchanged because this change reuses the existing commands and data contracts. The signed-in header uses the existing account model and authentication gates. Chat derives its badge from conversation read state. Notifications uses the unread total from the account-scoped snapshot, refreshed through the existing SignalR events.

## Verification on 28 November 2026

The Linux Release build and all five native checks passed. The .NET suite finished with 553 passed and six skipped. The skipped cases require Windows or an opt-in LiveKit environment. Avalonia renders at 800 and 1280 pixels verified the light and dark sidebar, visible unread badges, keyboard focus, headroom beside the expanded rail, and guest header state. The test suite includes a message arriving while Calendar is open and the badge clearing when the user returns to that conversation.

Verification ran in an isolated copy because the desktop checkout has existing credential configuration conflicts. The copy used the upstream configuration version and omitted the unresolved credential test file. The manual live-account, Windows and macOS cases remain pending. Impeccable guided the desktop visual polish and FreeLLMAPI supplied a bounded acceptance review. OpenCode delegation was blocked because the configured DeepSeek route was unavailable. Strix was not applicable to the presentation and existing read-state binding changes.

## Build acceptance

**DW-BUILD-01** is for a developer on a supported target OS with the prerequisites listed in the [README](../../README.md). Open the desktop root in VS Code, run **Build Fire User Connect**, and check for a successful task exit and `bin/Debug/net10.0/Fire User Connect.dll`. Record the host OS, SDK version and the build output. A failed prerequisite or compiler error should appear in the task output. Build artifacts may be regenerated using the same task.

**DW-BUILD-02** checks the local Git configuration. Inspect the checkout’s `origin` fetch/push hosts and current branch upstream. The hosts should be Azure Repos. A read-only remote query verifies access when authenticated. Record the outcome with credentials and URL user information removed.

On 28 November 2026, Linux .NET SDK 10.0.113 ran the Debug task’s exact project build from the desktop checkout with zero warnings and errors. Five native checks passed. The Release suite passed 575 tests and skipped six Windows or opt-in LiveKit tests. The Azure Repos fetch and push configuration was verified locally. The server rejected the available credentials during the read-only query.

The build procedure and credential traceability were updated. The application’s functional requirements, conceptual schema, use cases and sequence flows were reviewed unchanged for the build repair. Deterministic credential tests ran as part of Release. Strix was outside the build verification scope, FreeLLMAPI timed out on a synthetic checklist review, and the configured OpenCode model route was unavailable.

## Calendar, sidebar pin and availability

| Case | Steps with a disposable member account | Expected |
| --- | --- | --- |
| DW-05 Calendar | Open Calendar at 800 and 1280 pixels in light and dark themes. Scroll into the hourly agenda, move to Notifications and return. Repeat in a 12-hour locale, then switch to Arabic. In an empty slot, open the schedule editor and cancel. | The month controls and the start of the grid are visible on entry. One scroll area reaches the agenda. Time labels fit through AM/PM and a free slot opens the editor with the chosen day and hour. Calendar tabs show a single selected line. Cancel creates no schedule. |
| DW-06 Sidebar pin | With Calendar visible, hover over the collapsed rail. Move the pointer out. Hover again, check Pin, select another workspace page and move the pointer out. Unpin. Repeat with Tab and Space. | The unpinned rail expands over the workspace, which stays fixed. Pinning reserves 210 pixels and keeps the rail open across navigation. Unpin returns the workspace to its original position and the rail collapses after pointer and keyboard focus leave. The checked state and control name are exposed to assistive technology. |
| DW-07 Availability | Open the account menu and inspect Availability. Select Busy and then Offline with a disposable member. During a test call, inspect the account indicator again. | The menu lists Offline, Online, Away, Busy and Do Not Disturb in Angular order. The current manual choice is checked. Call-related statuses are shown by the indicator when reported by the service. The existing shared backend may later normalize Offline while a live connection remains. |

Use the existing fixture renderer to record the calendar, agenda, overlay and pinned cases. `DesktopWorkspaceRefinementTests` exercises the rail geometry, scroll restoration and status command. `WorkspaceTests` verifies the agenda hour labels and retains the overnight-event regression. `WorkspaceView` owns the pin for the current signed-in workspace. These changes affect native presentation and existing command bindings. The conceptual model, server authorization and persistence flows were reviewed unchanged.

**DW-08 Creation headers.** Open New schedule, Plan your time off, and New announcement at a narrow width in both themes. Each dialog displays an orange header with its own title and icon. Scroll the editor, tab through the fields, submit an invalid draft and cancel. The header stays in view, inputs and validation remain usable, and cancellation creates no record. `WorkspaceFormWindow` owns the header across the three editor forms. `WorkspaceFormUxTests` checks the title, icon, color and compact form layout.
