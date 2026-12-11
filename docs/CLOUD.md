# Cloud integration decision gate

## Decision (11 December 2026, revised for initial release)

Use the user's own Google Drive as the initial personal-library transport. No BRNV server or hosting is required for basic personal synchronization. Windows and, after separately authorized extension work, Chrome must use the same versioned library format. Local use remains unlimited without sign-in. Keep authentication, sync transport and future entitlements separate so a later server can be added without changing shortcut IDs or user data format.

`chrome.storage.sync` has no Windows client. Prefer narrowly scoped Drive `drive.file` access to a user-owned BRNV library file, with an explicit one-time file selection/link step on each client if necessary. Do not silently assume that files created by separate OAuth clients are mutually accessible. Test creation, listing, reading and updating the **same file ID** from both clients under one Google account before shipping. `appDataFolder` is a fallback candidate only if the two-client test proves shared access; its app-specific visibility is unverified for this setup. If neither candidate works safely, pause live sync and retain local JSON exchange until a verified transport is available.

Drive stores shortcut content in the user's account, under Google's storage and API quotas. No application server is deployed. Business team permissions and verified cross-platform purchases are deferred; those will need a trusted service and operating costs. Plan Free/Pro/Business in Core remains a policy model and does not limit shipped features.

### Authentication and account isolation

- Windows: system-browser Google OAuth authorization code with PKCE, state and loopback redirect; protect refresh credentials per Windows user. Chrome: extension OAuth/identity flow after separately authorized extension work. Request the narrow Drive scope needed by the tested file strategy. Do not ship a client secret or use email as a sync namespace.
- Bind each local sync baseline and Drive file ID to the verified Google account subject. On account switch, do not silently merge the old local library. Sign-out clears protected credentials and disconnects the cloud link; local shortcuts remain available.
- Store future verified entitlements separately from Google identity and shortcut content. Free local features do not depend on Drive availability. Business authorization will be enforced by a future server.

### Sync transaction

1. Local writes commit in SQLite and queue a per-account change; the expansion engine reads local data only.
2. The client fetches the last acknowledged cloud document and its provider revision, then compares it to its account-scoped baseline and current local state. Concurrent edits or delete-versus-edit create explicit conflicts. Tombstones preserve deletions.
3. Before choosing a single mutable file, verify whether the selected Drive API write supports a reliable atomic precondition for content updates. A read-then-write check is insufficient. If it does not, use immutable per-device change files with unique IDs, or another verified protocol that never overwrites concurrent edits. Test simultaneous offline writes from two clients.
4. Persist the new baseline only after Drive confirms the write and a read confirms the expected version. Apply remote changes to SQLite in one transaction, refresh the expansion engine, and retain an undo/recovery copy. Retry transient failures with bounded backoff; no polling in keyboard hooks.

First vertical slice: two Windows installations against test Drive accounts, then a separately authorized Chrome integration. Verify file access across OAuth clients, edit, delete, offline conflict, retry, account switching and recovery. Public rollout waits for both clients and data migration tests. Document clearly that shortcut content stored in Drive is not end-to-end encrypted by BRNV; add optional encryption only with a reviewed key-recovery design.

## Extension audit (10 December 2026)

Read-only inspection of [manifest.json](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/manifest.json), [shared/data.js](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/shared/data.js) and [background.js](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/background.js) on the extension's main branch:

- The extension has only the `storage` permission. It has no `identity` permission, Google OAuth flow, Drive API calls, BRNV account or backend. `folders`, `shortcuts` and `settings` use `chrome.storage.sync`; usage statistics use `chrome.storage.local`. Browser sync is tied to Chrome's own profile and cannot be read by the Windows application.
- Extension IDs are strings (`folder-<uuid>`, `shortcut-<uuid>`); its default folder is `folder-general`. Shortcut fields are `content`, `folderId`, `createdAt`, `updatedAt`, `enabled`, `name`, `trigger`. Desktop uses GUIDs, `Text`, `CategoryId`, `Favorite`, `Revision`, deletion markers and local usage counters. The extension deletes records by removing them, and deleting a folder removes its shortcuts. Those semantics cannot directly become a safe cross-device merge.
- The extension's JSON export is a version-1 transfer format, not a cloud protocol. Its sync storage may have quota constraints; larger libraries need a separate transport. No shared Google Drive app-data access has been tested. The extension repository was not changed.

## Implemented foundation

The Windows developer probe can exercise browser authorization and a real Drive round trip independently of the desktop library. Run `dotnet run --project tools/DriveProbe -- --self-test` for the local callback check. Run `dotnet run --project tools/DriveProbe` to open Google sign-in with the configured Windows client. On consent it creates a new file named `BRNV sync probe.txt` containing a fixed marker and reads that file by ID. The probe outputs the ID on success so the Chrome client can later check the same file. Each live run creates a separate file. Tokens stay in memory and the local library is never opened. A Windows pass alone does not establish Chrome compatibility.

Core now contains a transport-neutral `CloudDocument` v1 with string IDs, an opaque account namespace, server revision token, folders, shortcuts and tombstones. `CloudMerge.ThreeWay` compares a known base with local and remote snapshots; independent edits merge, concurrent edits/deletes remain explicit conflicts, and missing tombstones, account changes, future schema, duplicate triggers or dangling folder references fail closed. Personal usage and device-specific settings are excluded. Unit tests cover these cases. No desktop data is uploaded and no account controls appear yet.

This document is a draft protocol, not a deployed wire format. Before transport: define canonical serialization, base snapshot persistence per account, bounded validation, migration from extension string IDs, collision handling, verified concurrency control, retry and conflict UI. A returned merged document must never overwrite concurrent remote data.

To enable one account on both platforms, the extension will eventually need a separately authorized update. Desktop needs a Google OAuth client and external-browser PKCE flow with per-user protected tokens; Chrome needs a compatible sign-in flow. Billing/entitlements require a trusted account service independent of Drive storage.

No live OAuth flow or synchronization transport is implemented yet. No credentials are needed to build or run locally. Account navigation remains hidden until a real sign-in flow is available. The next implementation gate is a read/write compatibility test from Windows and Chrome. Statistics need device counters merged by maximum, reset epochs and separate opt-in before any stats sync.

Core contains a tested `GoogleAuthorization` helper for PKCE authorization URL creation and callback state/redirect checks. It does not exchange codes, store credentials, launch a browser or enable account UI. Public client IDs can be configured at build/deployment time; never commit refresh tokens or private credentials.

Desktop now also has a token-exchange component that sends a verified authorization code and PKCE verifier to Google's token endpoint. It keeps returned tokens in memory, reports generic errors and has synthetic HTTP tests. It is not connected to the UI; secure token storage, refresh, account validation and Drive operations remain unimplemented.

## Verification status (11 December 2026)

Google Cloud project `brnv-text-shortcuts` was created without linking a paid hosting service. In the console, Google Drive API is enabled; Google Auth Platform is configured as External in Testing mode with the project owner's Gmail account as the only test user and support/contact address. The only configured Drive scope is `https://www.googleapis.com/auth/drive.file` (listed by Google as non-sensitive); no full-Drive scope was added. The following **public client IDs** were verified in the console on 11 December 2026:

Testing mode is temporary: according to [Google's OAuth audience guidance](https://support.google.com/cloud/answer/15549945?hl=en), when an External app requests a scope beyond basic profile/email/openid, test-user authorizations and refresh tokens expire after seven days. `drive.file` therefore requires users to reauthorize during testing. Before public release, complete the appropriate consent-screen publication and any required verification; do not treat Testing mode as a production sync solution.

- Windows Desktop app: `438456051592-rrs57v395f3a1jqb016krpk5msaqb643.apps.googleusercontent.com`
- Chrome Extension for the [published BRNV item](https://chromewebstore.google.com/detail/brnv-text-shortcuts/gknleebgchfajpjiijjmbbikfpdabmon): `438456051592-dmvm744jkdq1ivilq9pae7ou5ocp3ijr.apps.googleusercontent.com`

These IDs identify OAuth clients; they are not access tokens and do not by themselves authorize Drive access. No client secret, refresh token or user data is committed. The extension still has only `storage` permission and no OAuth implementation. No authorized desktop or extension access token is available to run a real Drive `files.create`/`files.get`/`files.update` round trip. **Cross-client access is not verified.** Google's [Drive scope guide](https://developers.google.com/workspace/drive/api/guides/api-specific-auth) defines `drive.file` as per-file access for files created or opened by the app; it does not by itself prove that these particular two clients can see the same file. The [Drive v3 update reference](https://developers.google.com/workspace/drive/api/reference/rest/v3/files/update) documents content updates, but does not state an atomic content-write precondition in its request parameters. Do not treat a successful read followed by a write as a concurrency guarantee.

The executable test now needs live OAuth flows in both clients. Use a disposable Drive file with synthetic content: create from client A; list/get by ID from B; update from B; read from A; then attempt simultaneous stale writes and verify no lost update. Record only pass/fail and non-sensitive file IDs, never access tokens or user shortcut content. Until this passes, the app must continue reporting cloud sync unavailable.

For a Google Desktop client configured with a client secret, pass the path to its downloaded installed-client JSON as the probe's sole argument. Keep that developer file outside the repository. End users do not supply client configuration.

