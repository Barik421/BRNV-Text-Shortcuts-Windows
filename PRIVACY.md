# Privacy — local preview

## What this build does

The application stores shortcut names, triggers, replacement text, categories, favorites, enabled state, creation/modification timestamps, revisions, deletion markers and local use totals in a per-user SQLite database. Windows retains deleted shortcuts and folder membership locally for 30 days from local deletion or receipt of a synced deletion. Expired entries are removed on database open or Trash refresh. Backups can retain older copies. Deletion is not secure erasure. Local usage records contain device identifier, local-calendar day, expansion count and estimated characters saved. Settings include random device and installation identifiers; neither represents a unique person.

Local expansion works offline without an account. In the local Drive preview, enabling sync authorizes the transfer of shortcut and folder data to the selected Google account. Developer analytics delivery remains disabled.

## Optional Business folders

Signed-in Windows clients periodically check Cloudflare for shared folders, including while minimized. The Business owner and authorized editors send shared names, triggers, replacement text, formatting and template definitions over HTTPS. Field labels, default values and dropdown choices are visible to authorized members. Answers typed at expansion time are inserted locally and are not sent to the team service. Shared templates cannot read clipboard placeholders. Formatted insertion still uses the local clipboard as described below. Cloudflare D1 stores them with account IDs, permission grants and revisions. The service can read them. Do not share secrets. Personal shortcuts are not uploaded to this endpoint. Members can read and copy shared content. Revocation blocks new reads and writes but cannot recall copies. The next sync removes revoked entries from the active library. Deletion bypasses local Trash. Provider backups may retain deleted data. Expiry suspends access without erasing folders.

## Keyboard and clipboard processing

When you paste into the Windows shortcut editor, BRNV reads Unicode text and available HTML or RTF locally to recover supported formatting. Pasted text and style ranges become part of the shortcut when saved. Raw source markup is not retained by this import. This is separate from the dynamic clipboard field.

The Windows ⟦clipboard⟧ template field reads plain Unicode text once at expansion, after target checks. Preview uses fictional data. Only the placeholder is stored in the shortcut and synced. Expansion sends the resulting text to the focused application using Unicode input, even when paste mode is enabled. Check the clipboard before expanding a template in a shared conversation. Newline handling depends on the receiving app.

A Windows low-level keyboard hook translates key events for candidate matching. The prefix tree retains only a matching position; it does not keep a typed history. No keystroke log is written. Focus changes, mouse actions and navigation clear candidate state. Injected input is ignored to prevent recursion.

Before insertion the app checks foreground process exclusions and UI Automation's focused-element password flag. It queries process names for exclusion comparisons and does not store them as usage events. No window titles or field values are read for detection. Missing/failed UI Automation prevents insertion, but incorrectly labeled custom sensitive fields may still permit it. Use exclusions for password managers and other sensitive applications. The app neither requests administrator access nor bypasses Windows security boundaries.

Unicode insertion leaves the clipboard untouched. Formatted shortcuts automatically use clipboard paste, even if the optional plain-text paste setting is off. Templates containing the clipboard field stay plain. Clipboard insertion temporarily reads the clipboard data object, replaces it with shortcut text, sends paste and attempts to restore the prior data after 350–1500 milliseconds if the clipboard sequence is unchanged. Clipboard history and third-party managers may retain the temporary replacement. Rich/delayed clipboard formats and slow paste consumers may not restore or paste correctly. Clipboard contents are not logged or sent anywhere by BRNV.

## Personal statistics

An expansion is counted when the insertion method reports success. Windows cannot independently confirm the final editor content. Character estimates count Unicode scalar values, subtract trigger length and clamp at zero. Time estimates divide saved characters by the configurable characters-per-minute assumption. Dates use the current local calendar; travel/time-zone changes can affect day grouping. Personal statistics do not depend on developer analytics consent. Reset removes local daily records and per-shortcut usage counters.

## User controls and data lifecycle

Import/export supports BRNV JSON and documented external JSON/CSV structures. Processing and preview stay on the device. Settings selects the whole library or a folder; folder export includes only that folder's shortcuts. Imported HTML may become plain text; third-party template commands are not executed. Exports contain shortcut content in readable form and should only be shared intentionally.

Pause from the tray or Ctrl+Alt+F8 by default, exclude applications, disable shortcuts, or exit to stop hooks. Use JSON export for portable shortcuts/categories, database backup for the full local library, and reset statistics for counters. JSON import does not merge usage totals. Restore retains this installation's device identifier and clears restored analytics consent. A separate pre-restore database copy is retained locally in the recovery subfolder for each successful validation/restore attempt. These copies are not automatically pruned. Automatic backups are enabled by default for new settings or settings without this field. An explicitly saved opt-out remains respected. When enabled and the application is running, it checks at startup, after settings are saved and hourly, and creates a copy when the last automatic copy is at least 24 hours old. Only the latest two completed automatic copies are retained in the backups subfolder; older automatic copies are removed only after a new copy succeeds. Manual and recovery copies are not pruned. Disabling keeps existing copies and allows an in-progress copy to finish. Backup work runs locally without network access.

The database, exports, backups and recovery copy are not encrypted at rest. Windows user-profile access controls are the main local boundary; they do not protect against software running as the same user. Keep backups private. Unpackaged builds do not automatically remove the data directory when their executable is deleted. Remove the per-user BRNV folder manually only after exiting and backing up anything needed. Future MSIX data retention and uninstall behavior require package testing.

## Future optional analytics

The current provider is a no-op, even when consent is selected. Event names are explicitly allowlisted; only numeric `count` and `duration_ms` properties are currently accepted. Error strings, paths, names, triggers, replacement text, keyboard input, clipboard contents, passwords, titles, email addresses and Google identifiers are not allowed. The application stores no analytics queue.

A future PostHog EU provider needs a configurable HTTPS endpoint, public ingestion token and explicit consent. Configuration alone will not enable it. Installation-level DAU/MAU/retention must not be described as unique people. High-frequency activity must be summarized daily. Withdrawal must cancel in-flight/queued work and discard pending data; tests must establish those guarantees before adding transport. Analytics failures must never block local features. Session recording and automatic content capture must stay off.

## Optional Drive sync in local test builds

Manual or automatic sync uploads library snapshots containing names, triggers, replacement text, folder membership, stable IDs and enabled state. Older snapshots can retain deleted content. Windows protects its background refresh credential with DPAPI for the current Windows user. Disabling automatic sync stops its timer from syncing and removes the Windows refresh credential. Disabling it in Chrome stops scheduling sync. Existing Drive snapshots remain. See [Drive sync behavior and limits](docs/CLOUD.md).

Opening Profile with automatic Drive sync connected requests the Google display name and email address for display. The Windows helper checks the Drive account identifier and passes the result encrypted for the current Windows user. BRNV does not save these profile fields or send them to analytics. Synced library snapshots include aliases, template definitions and formatting. Chrome reads the complete snapshot to merge changes even though its editable Drive library excludes desktop-only rows.

## Accounts service under development

Windows Profile offers optional Google sign-in for BRNV separately from Drive. Explicit sign-in creates or retrieves the BRNV account on Cloudflare. Windows protects a separate refresh token with current-user DPAPI. Opening Profile while connected refreshes the Google session and sends only the Google ID token to the BRNV account service over HTTPS. Sign-out removes the local account session. It does not erase server records, revoke Google consent or disconnect Drive. Cloudflare processes network metadata. Automated tests use synthetic identities. When configured, the service processes a Google ID token in memory and stores the stable Google subject, BRNV account ID and creation time. These identifiers are personal data. Subscription records contain provider, event and subscription identifiers, account ID, revision, plan, status and timestamps. Records persist until explicitly removed. No automatic deletion is implemented. Application code does not log tokens. The separate team folder endpoint accepts shared shortcut content. Review infrastructure logging, retention and deletion before public release.

The Cloudflare account service also stores trial start and end times, plan, billing interval, seat capacity and assignments between owner and employee account IDs. Only the owner can list their team. No contact list or payment details are processed. Removing a seat deletes its assignment. Trial records remain to prevent repeat activation.

## Team invitations

BRNV account login requests Google openid and email. The API reads verified email from the signed ID token for invitation matching. Drive permissions are separate. Pending invitations store sender and recipient email addresses, owner, seat, previous holder if applicable and expiration in Cloudflare D1. The recipient sees the sender address. Acceptance records the recipient address on the assigned seat until reassignment or removal. Acceptance, decline or withdrawal removes the pending record. Invitations expire after seven days and a daily cleanup removes expired records.

When email delivery is configured, inviting an employee sends their address and a fixed notification to the configured email service (Cloudflare Email Sending or Brevo). No invitation code, owner email, Google credentials or shortcut data are included. Delivery providers process email and delivery metadata under their own policies. BRNV does not request mailbox access or read contacts. It records submission status and keeps a recipient hash, owner ID and attempt time for rate limiting. These pseudonymous counters are removed by the daily cleanup once older than 24 hours. Without a configured sender only the in-app invitation is created.
