# Operations

Prerequisites: existing .NET 10 SDK/package cache, Python 3, repository dependencies. Full desktop builds additionally require the documented native C++ toolchain/SDK. X11 remote input requires the development packages listed in the [README](../../README.md#build-and-run). Strix source review requires installed Strix 1.7.1-compatible flags, working Podman Docker compatibility/socket, the already-cached sandbox image and a verified private provider configuration. No provider key belongs in Git or command-line arguments.

Local configuration lives at `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "UserIdentityDesktop", "config.json")`. On startup, valid preferences are read, any legacy refresh field is excluded, and a sanitized file replaces the old one before the service is exposed. Invalid legacy origins become the existing HTTPS default, without a restored session. A user signs in for each new process. Email/theme persist; Windows profile ACL behavior is unchanged and Unix modes are owner-only.

Malformed JSON, unreadable settings or failed replacement now fail visibly. Diagnose the profile permissions and JSON shape in a disposable copy; do not silently discard a real user's settings. Do not place raw settings or credentials in support logs. Existing backups can contain old plaintext credentials; they are not automatically searched or deleted. Revoke old sessions at the identity server if an exposure is suspected.

No application service, firewall, database, migration, release, version or deployment changes were performed. An upgrade must distribute the reviewed build through the existing packaging process; source edits do not secure already-installed binaries. Rollback must not restore the original plaintext-token implementation for ordinary use; retain a sanitized preference-only file and require re-authentication. Backup/restore and OS keystore procedures were not exercised or newly implemented.

The source-review launcher preserves raw reports in a printed temporary artifact path and removes its own ephemeral containers/network. Inspect `run.json`, tool history, findings and coverage; successful process exit alone does not prove complete coverage or truthful model prose. A provider rate/context/authentication failure is blocked/incomplete, never a clean scan. Unknown gateway price accounting is not a verified dollar-cost cap.

## Linux display recovery

Exit Fire User before changing window backends because the next launch otherwise
activates the existing process. Set `FIREUSER_FORCE_X11=1` when native Wayland
windowing causes compositor-specific issues and X11/XWayland is available. Unset
it when returning to automatic selection. There is no data migration.
