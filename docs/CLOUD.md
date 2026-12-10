# Cloud integration decision gate

## Decision (11 December 2026)

Use one BRNV account and one small BRNV sync service for Windows, the Chrome extension and future macOS. Google is the first identity provider, not the database. The service assigns an opaque BRNV account ID after validating a Google OpenID Connect ID token, stores personal-library revisions and later verifies Pro/Business entitlements. All clients use the same versioned document contract. Free users receive basic personal synchronization; local use remains unlimited without sign-in.

Do not use `chrome.storage.sync` or Google Drive `appDataFolder` as the shared source of truth. Chrome storage has no Windows client. Google limits app-data access to the application that created it; access across desktop and extension OAuth clients remains unverified. A Drive-file workaround would still leave Business membership, purchase verification and conflict handling without a trusted authority. The service is the single consistent design for all three platforms. Google Drive could be offered later as optional user-owned backup, not live sync.

The service needs hosting and storage once deployed. Start with a low-cost managed or self-hosted deployment after measuring active accounts and data volume; do not promise permanent zero cost or bind the data contract to one host. No provider, production account, credentials or paid service has been configured yet.

### Authentication and account isolation

- Windows: system-browser Google OAuth authorization code with PKCE, state and loopback redirect; protect refresh credentials per Windows user. Chrome: extension OAuth/identity flow after separately authorized extension work. Both receive a short-lived Google ID token, which the service verifies for issuer, audience, signature, expiry and subject before issuing a BRNV session. Never use email as the account key.
- The service maps provider subject to an opaque BRNV account ID. Every read/write is authorized against that account or a Business workspace membership. Sign-out revokes the app session and clears protected tokens and the account's cached sync baseline. Signing into a different account must present an explicit import/link choice; it never silently merges the existing local library.
- Store verified entitlements separately from Google identity and shortcut content. Free local features do not depend on service availability. Business permissions are enforced server-side.

### Sync transaction

1. Local writes commit in SQLite and queue a per-account change; the expansion engine reads local data only.
2. The client fetches the last acknowledged cloud document and its opaque revision/ETag, then compares it to its account-scoped baseline and current local state. Concurrent edits or delete-versus-edit create explicit conflicts. Tombstones preserve deletions.
3. If conflict-free, send a conditional write using the fetched revision. The server validates account, schema, IDs, folders, triggers, document size and the revision before atomic commit. On a revision mismatch, refetch and recompute; never overwrite by timestamp alone.
4. Persist the new baseline and server revision only after the server acknowledges the write. Apply remote changes to SQLite in one transaction, refresh the expansion engine, and retain an undo/recovery copy. Retry transient failures with bounded backoff; no polling in keyboard hooks.

First vertical slice: two Windows test installations/accounts against a disposable test service; verify edit, delete, offline conflict, retry, account switching and recovery. Then adapt Chrome behind the same contract with separate authorization. Public rollout waits for both clients and data migration tests. User shortcut content is sensitive; transport uses HTTPS, server storage needs access controls, retention/deletion policy and backups before launch.

## Extension audit (10 December 2026)

Read-only inspection of [manifest.json](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/manifest.json), [shared/data.js](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/shared/data.js) and [background.js](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/background.js) on the extension's main branch:

- The extension has only the `storage` permission. It has no `identity` permission, Google OAuth flow, Drive API calls, BRNV account or backend. `folders`, `shortcuts` and `settings` use `chrome.storage.sync`; usage statistics use `chrome.storage.local`. Browser sync is tied to Chrome's own profile and cannot be read by the Windows application.
- Extension IDs are strings (`folder-<uuid>`, `shortcut-<uuid>`); its default folder is `folder-general`. Shortcut fields are `content`, `folderId`, `createdAt`, `updatedAt`, `enabled`, `name`, `trigger`. Desktop uses GUIDs, `Text`, `CategoryId`, `Favorite`, `Revision`, deletion markers and local usage counters. The extension deletes records by removing them, and deleting a folder removes its shortcuts. Those semantics cannot directly become a safe cross-device merge.
- The extension's JSON export is a version-1 transfer format, not a cloud protocol. Its sync storage may have quota constraints; larger libraries need a separate transport. No shared Google Drive app-data access has been tested. The extension repository was not changed.

## Implemented foundation

Core now contains a transport-neutral `CloudDocument` v1 with string IDs, an opaque account namespace, server revision token, folders, shortcuts and tombstones. `CloudMerge.ThreeWay` compares a known base with local and remote snapshots; independent edits merge, concurrent edits/deletes remain explicit conflicts, and missing tombstones, account changes, future schema, duplicate triggers or dangling folder references fail closed. Personal usage and device-specific settings are excluded. Unit tests cover these cases. No desktop data is uploaded and no account controls appear yet.

This document is a draft protocol, not a deployed wire format. Before transport: define canonical serialization, base snapshot persistence per account, bounded validation, migration from extension string IDs, collision handling, optimistic conditional writes using the provider revision/ETag, retry and conflict UI. A returned merged document must never overwrite remote data without a successful conditional write; on precondition failure, fetch and merge again.

To enable one account on both platforms, the extension will eventually need a separately authorized update. Desktop needs a Google OAuth client and external-browser PKCE flow with per-user protected tokens; Chrome needs a compatible sign-in flow. The common cloud namespace must be verified by a two-client read/write test before choosing Drive app-data. Billing/entitlements require a trusted account service independent of cloud storage.

No OAuth or synchronization transport is implemented yet. No credentials are needed to build or run locally. Account navigation remains hidden until a real sign-in flow is available. The next implementation gate is a disposable service prototype and a reviewed identity/retention design. Statistics need device counters merged by maximum, reset epochs and separate opt-in before any stats sync.
