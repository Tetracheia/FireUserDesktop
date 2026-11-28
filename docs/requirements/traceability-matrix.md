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
| NFR-SEC-002 | Existing interfaces/callers and successor credentials | Existing `ApiContractTests.Refresh_RotatesBothCredentials_AndNextRefreshUsesSuccessor` (full suite blocked by native build); new focused tests above | Compatibility remains a full-suite gate |
| NFR-SEC-004 | Both `tests/security/` launchers | Executed positive regression launcher and foreign-target rejection checks | Tool evidence in security results |

Conceptual schema: reviewed unchanged domain, local persistence impact documented. Sequence/use case: created for changed behavior. Non-security feature requirements and uninspected legacy modules: not claimed reviewed.
