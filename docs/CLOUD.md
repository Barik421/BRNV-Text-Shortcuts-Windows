# Cloud integration decision gate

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
