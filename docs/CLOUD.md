# Cloud integration decision gate

## Extension audit (10 December 2026)

Read-only inspection of [manifest.json](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/manifest.json), [shared/data.js](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/shared/data.js) and [background.js](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/background.js) on the extension's main branch:

- The extension has only the `storage` permission. It has no `identity` permission, Google OAuth flow, Drive API calls, BRNV account or backend. `folders`, `shortcuts` and `settings` use `chrome.storage.sync`; usage statistics use `chrome.storage.local`. Browser sync is tied to Chrome's own profile and cannot be read by the Windows application.
- Extension IDs are strings (`folder-<uuid>`, `shortcut-<uuid>`); its default folder is `folder-general`. Shortcut fields are `content`, `folderId`, `createdAt`, `updatedAt`, `enabled`, `name`, `trigger`. Desktop uses GUIDs, `Text`, `CategoryId`, `Favorite`, `Revision`, deletion markers and local usage counters. The extension deletes records by removing them, and deleting a folder removes its shortcuts. Those semantics cannot directly become a safe cross-device merge.
- The extension's JSON export is a version-1 transfer format, not a cloud protocol. Its sync storage may have quota constraints; larger libraries need a separate transport. No shared Google Drive app-data access has been tested. The extension repository was not changed.

## Implemented foundation

Core now contains a transport-neutral `CloudDocument` v1 with string IDs, an opaque account namespace, server revision token, folders, shortcuts and tombstones. `CloudMerge.ThreeWay` compares a known base with local and remote snapshots; independent edits merge, concurrent edits/deletes remain explicit conflicts, and missing tombstones, account changes, future schema, duplicate triggers or dangling folder references fail closed. Personal usage and device-specific settings are excluded. Unit tests cover these cases. No desktop data is uploaded and no account controls appear yet.

This document is a draft protocol, not a deployed wire format. Before transport: define canonical serialization, base snapshot persistence per account, bounded validation, migration from extension string IDs, collision handling, optimistic conditional writes using the provider revision/ETag, retry and conflict UI. A returned merged document must never overwrite remote data without a successful conditional write; on precondition failure, fetch and merge again.

To enable one account on both platforms, the extension will eventually need a separately authorized update. Desktop needs a Google OAuth client and external-browser PKCE flow with per-user protected tokens; Chrome needs a compatible sign-in flow. The common cloud namespace must be verified by a two-client read/write test before choosing Drive app-data. Billing/entitlements require a trusted account service independent of cloud storage.

No OAuth or synchronization transport is implemented. No credentials are needed locally. Account navigation is hidden until functional integration is prioritized. The owner has deferred Google sign-in, synchronization and Store publication to the final delivery stage.

Google documents application data as belonging to the application, not as a user-visible shared folder. It cannot be assumed that two unrelated OAuth applications see one another's app data: [Google Drive application data](https://developers.google.com/workspace/drive/api/guides/appdata).

Before choosing appDataFolder:

1. With owner authorization, inspect the extension's OAuth client/project and export format. Do not modify the extension as part of this repository task.
2. Configure desktop and extension clients under a compatible Google Cloud application/project. Use a test account, minimal `drive.appdata` scope and desktop browser-based PKCE/state flow.
3. Write a uniquely identified test record from each client, then list/read/update/delete it from the other. Verify account switching and token revocation. A shared account or matching client name is not evidence of shared access.
4. Record the actual project/client configuration and results without committing tokens/secrets. Compatibility remains **unverified** until this test passes.

If the clients cannot share the same app-data namespace, consider a user-selected Drive file accessible to both explicitly authorized clients using appropriate file-scoped access, or a user-selected folder managed by an existing sync client. Verify permission semantics for both clients first; neither is an automatic drop-in solution. Both can avoid an always-on developer backend. Manual versioned JSON exchange is the current offline alternative.

The future document needs schema version, account namespace, stable IDs, writer/device IDs, base revision, updated timestamp, tombstones and optimistic concurrency metadata. Keep conflicting edits until a user resolves them. Use retry with backoff and connectivity recovery, no constant polling. Do not merge a newly signed-in account into the previous account's library implicitly. Statistics require device counters merged by max, reset epochs and optional consent separate from developer analytics.

Store refresh tokens in Windows Credential Manager or DPAPI-backed per-user storage. Never ship service accounts, private OAuth keys or custom password authentication. Google OAuth credentials/consent configuration and extension compatibility are required external configuration for Phase 2, not prerequisites for Phase 1.
