# Credential domain impact

**Reviewed unchanged:** an account owns server-issued authentication sessions; a session belongs to exactly one server origin. The backend remains authoritative for identity, privileges, expiry and revocation. No database entity, backend schema, migration or protocol shape changes.

Local state changes: desktop preferences retain the selected server, saved email and theme. A refresh credential now belongs only to the current process session, rather than persistent preferences. Access tokens and identity projections remain transient. A configuration origin change does not transfer the previous session to that origin.

See [sequence](sequences/desktop-credentials.md) and [code guide](../handover/code-guide.md) for the implementation boundary; this is an impact assessment, not a reconstruction of uninspected legacy domains.
