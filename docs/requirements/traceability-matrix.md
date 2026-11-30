# Credential security traceability

Test class: `Tests/DesktopCredentialSecurityTests.cs`. Scripts: [deterministic regressions](../../tests/security/run-credential-regressions.py), [bounded Strix source review](../../tests/security/run-strix-credential-review.py).

| Requirement | Code | Exact test method | Acceptance/security case |
| --- | --- | --- | --- |
| FR-SEC-001 | `Data/ConfigurationService.cs` normalization/setter | `Configuration_InvalidOriginDoesNotMutateState`; `Configuration_CanonicalOriginPreservesSessionButDifferentOriginClearsIt` | UAT-SEC-002, SEC-DESK-002 |
| FR-SEC-001,003 | `Data/AuthService.cs` origin binding | `Auth_ServerChangeCannotReceiveExistingCredentials`; `Auth_ServerChangeRejectsPendingRefreshSuccessor` | UAT-SEC-003, SEC-DESK-003 |
| FR-SEC-003 | Origin-bound overload in `IAuthService`/`AuthService`; user/chat/meeting hub callbacks capture their server | `Auth_OldConnectionCannotObtainNewOriginsCredential` | UAT-SEC-003, SEC-DESK-003; actual reconnect integration pending |
| FR-SEC-002, NFR-SEC-001 | `Data/ConfigurationService.cs` JSON exclusion and load cleanup | `Configuration_PersistsPreferencesButNeverRefreshCredentials`; `Configuration_LoadRemovesLegacyCredentialsBeforeUse` | UAT-SEC-001, SEC-DESK-001 |
| FR-SEC-003, NFR-SEC-003 | `Data/AuthService.cs` session generation and logout | `Auth_LateLoginOrRefreshCannotRestoreLoggedOutSession`; `Auth_LateLogoutResponseCannotClearNewLogin` | UAT-SEC-004, SEC-DESK-004 |
| FR-SEC-004 | `Data/ConfigurationService.cs` load/save | `Configuration_MalformedFileFailsWithoutOverwritingIt` | UAT-SEC-005, SEC-DESK-005 |
| NFR-SEC-002 | Existing interfaces/callers and successor credentials | Existing `ApiContractTests.Refresh_RotatesBothCredentials_AndNextRefreshUsesSuccessor` and focused cases above | Verified in the Linux Release suite on 28 November 2026 |
| NFR-SEC-004 | Both `tests/security/` launchers | Executed positive regression launcher and foreign-target rejection checks | Tool evidence in security results |

Conceptual schema: reviewed unchanged domain, local persistence impact documented. Sequence/use case: created for changed behavior. Non-security feature requirements and uninspected legacy modules: not claimed reviewed.

## Desktop chat recency and timeline

Conversation recency, stable selection and chronological history merge use `ViewModels/ChatViewModel.cs`. Conversation row readability and action access use `Views/ChatView.axaml`. Functional and usability acceptance is recorded in [Desktop chat ordering and conversation rows](../native-collaboration.md#desktop-chat-ordering-and-conversation-rows). Conceptual schema, use cases and sequence flows were reviewed unchanged.

## Desktop session restore

| Requirement | Implementation | Verification |
| --- | --- | --- |
| FR-DESK-RESUME | `MainViewModel.TryAutoLoginAsync`, origin-bound storage in `ConfigurationService`, startup rotation in `AuthService` | `RestartRestoresAndRotatesTheRefreshTokenUntilTheServerRejectsIt`, UAT-RESUME-01 |
| FR-DESK-RENEW | Serialized access-token renewal and replacement of the vault value on successful rotation | `ScheduledRefreshRetriesTemporaryFailureAndSavesItsSuccessor`, UAT-RESUME-02 |
| NFR-DESK-VAULT | Use the current user’s OS vault and clear the settings handle on sign-out, origin change, or server rejection | `VaultCredentialIsScopedToTheOriginAndRemovedOnSignedOutLogout`, `FailedVaultWriteClearsTheOldRefreshTokenFromRestartButKeepsTheCurrentSession`, UAT-RESUME-03 |

See [desktop auto-login acceptance](../testing/desktop-autologin.md) for the sequence and verification boundaries. The server-side credential schema and authorization model were reviewed unchanged.

## Linux display backend

| Requirement | Code | Verification |
| --- | --- | --- |
| FR-DESK-DISPLAY-001 | `Program.BuildAvaloniaApp`, `ScreenSources.IsWayland`, `DesktopToastPresenter`, `IncomingCallWindow` | UAT-DISPLAY-001 through 003, [UAT-DISPLAY-005](../incoming-call-presentation.md), `Capture_RefusesXWaylandFallbackEvenWhenDisplayExists` |
| NFR-DESK-DISPLAY-001 | `Native/CMakeLists.txt`, `Native/desktop_input_unavailable.cpp` | UAT-DISPLAY-004, `bridge_abi_lifecycle` with and without X11 development files |

The conceptual schema, screen-sharing sequence, and use cases were reviewed
unchanged. The display backend is selected before the app starts and introduces
no domain state or portal permission transition.
