# Personal Google Drive sync — local preview

## Verified on 12 December 2026

A live test used the Windows local-auto build, the unpacked BRNV Chrome extension 1.0.1 in the main profile, and the same Google test account. A fresh, disabled shortcut in Windows received a unique test value after both clients were connected. The extension observed that exact value, saved a different reply locally, and the Windows SQLite record then contained the exact reply. The complete round trip took 86 seconds with neither sync button pressed. This is one observation, not a latency guarantee. An earlier diagnostic run that manually started the Windows helper is excluded from that result.

Manual library and folder transfer and read/write access to the same synthetic Drive file were also observed. Parallel independent changes, incompatible edits, deletion and repeat sync were exercised against a simulated Drive API. Live concurrent offline edits, recovery after revoked access, large libraries and a second physical computer still need testing.

## Connect and use the local builds

1. Launch the local Windows build with `tools/DriveProbe/Start-LocalSync.ps1`. The current development launcher expects the locally built desktop executable and DriveProbe helper under `artifacts/local-conflicts`, the local .NET runtime, Node.js under Program Files, and the developer's desktop OAuth client configuration outside the repository. This setup is for development. End users should only have to sign in.
2. Load the local extension from `artifacts/extension-source` in the intended Chrome profile. On the extension details page verify version 1.0.2. The tested manifest uses a module service worker and the storage, identity and alarms permissions. Version 1.0.0 lacks the background sync worker. Refreshing a settings tab can show new controls while Chrome still runs the old manifest. Reload the extension itself and verify the version.
3. In **BRNV's own Settings**, under data management, enable automatic Drive sync. Enable automatic Drive sync separately in the extension settings. Authorize the same Google account on both platforms. Manual sync remains available. Normal library sync discovers its data automatically. The file ID input belonged to the earlier compatibility probe.
4. Save edits and leave the Windows shortcut editor. The Windows timer checks roughly once a minute while BRNV is running, including in the tray. It skips cycles whenever the editor is open. Closing the editor lets the next tick proceed. Chrome schedules periodic checks at one-minute intervals while running and requests an earlier check after a local library edit. Browser scheduling can delay it. Local edits can be made offline and are compared on a later successful cycle.

## Data and merge behavior

Windows reads SQLite. Chrome reads its extension library from chrome.storage.sync. Each uses its own Google OAuth client and the drive.file scope. No BRNV hosting is needed. The clients discover user-owned Drive files through the brnvLibraryV1 property. Each changed library is uploaded as a new JSON snapshot with a parent revision. Files can share a name. The old synthetic probe file does not participate.

The shared fields are stable folder and shortcut IDs, folder names, shortcut names, triggers, replacement text, folder membership and enabled state. Chrome's General folder corresponds to an unfiled Windows shortcut. Favorites, folder pins, usage counters, statistics and device settings are outside this format. Historical snapshots can retain deleted text on Drive. BRNV does not encrypt these snapshots end to end.

The local baseline identifies the Drive account and last accepted file. The clients compare records against that common baseline. Independent record edits can merge. Incompatible edits to one record, including deletion versus modification, stop the merge. The implementation can reconcile two compatible heads using a common ancestor. More than two heads, ambiguous ancestry, invalid references, unsupported IDs or conflicting triggers can block sync. In the local development build, manual sync offers a choice between conflicting versions of the same record. For two live shortcuts it also offers to keep both with a distinct trigger. Background sync waits for that choice. Structural errors such as invalid folder references still require separate recovery. Do not delete revisions or switch accounts to try to clear a conflict. Revision pruning, recovery and large-library behavior under Chrome storage quotas remain release work.

Windows applies the merged library in a SQLite transaction and checks that the original local snapshot still matches. Chrome checks local state again before applying the result. The active protocol lives in tools/DriveProbe/library-sync.mjs and its extension counterpart. The Core CloudDocument prototype uses a different representation. The local preview detects deletions by absence relative to a baseline.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Windows sync button is missing | Check the running executable path and launch with the development script. The desktop hides these controls when its helper or client configuration is missing. |
| Windows receives changes only after editing ends | Save or leave the shortcut editor, then allow another timer interval. Protect any unsaved draft. |
| Chrome shows sync controls but receives nothing | Check the actual installed version, profile, auto setting, worker and periodic alarm. During testing the old manifest was loaded even though updated settings files were visible. |
| Google requests sign-in again | Windows background sync requires a refresh credential protected for the current Windows user with DPAPI. Chrome uses its identity API. The OAuth project is in External Testing. Reauthorization can be necessary. |
| Chrome shows an exclamation badge | A background attempt failed. Check account, consent and connectivity. Manual sync can report a conflict. A baseline from another account is rejected. |
| Shortcuts do not expand in a Chrome profile | Chrome handles matching first. Windows waits 85 ms and only replaces a trigger still present at a collapsed caret in a verified field. If Chrome does not expose a UI Automation text range, Windows skips automatic insertion. Refresh the extension and the tab or use quick search. |

## Configuration and release boundary

The Google project is brnv-text-shortcuts. Drive API is enabled. The public Windows client ID is 438456051592-rrs57v395f3a1jqb016krpk5msaqb643.apps.googleusercontent.com. The public Chrome client ID is 438456051592-dmvm744jkdq1ivilq9pae7ou5ocp3ijr.apps.googleusercontent.com for extension gknleebgchfajpjiijjmbbikfpdabmon. Keep authorization codes, tokens, private client configuration and real library contents out of logs and source control.

These results apply to the local test builds. Public OAuth rollout, production packaging, sign-out/account switching, conflict resolution and Store publication remain open. Google documents the [per-file scope](https://developers.google.com/workspace/drive/api/guides/api-specific-auth) and [test audience restrictions](https://support.google.com/cloud/answer/15549945?hl=en).

### Desktop fields and profile in local builds

Update both clients before syncing. Readers accept revisions 1 and 2. New writes use schema 2 under the existing discovery tag, so older readers reject incompatible data. Formatting ranges refer to UTF-16 offsets after collapsing packed custom fields to their display markers. Empty formatting clears styles. Chrome excludes templates and formatted rows from its editable Drive projection. Before merging it restores these rows from its last acknowledged baseline. Removing a Chrome folder leaves protected rows unfiled. Concurrent edits can still require conflict resolution. A conflicting legacy Chrome copy stops sync. Keep both local libraries until conflicts have been reviewed.

Profile uses the existing Drive permission and verifies the returned permission ID against the saved baseline. Connecting enables automatic library sync. Disconnecting removes the local refresh credential and keeps the account binding, local data and Drive history. This does not revoke the Google grant. The profile shows current free access. Organization membership and billing are not connected.

Verification covered SQLite, both protocol copies and the Chrome adapter with simulated Drive responses, plus a separate live read of the connected profile. A live schema 2 test on 2026-12-17 used a unique Drive discovery tag, synthetic rows, separate SQLite databases and the installed Chrome extension's Google identity with an in-memory test library. Windows uploaded a folder with plain, formatted, dynamic and combined shortcuts. Chrome exposed only the plain row, changed it, uploaded and read it again. Both the original test database and a fresh Windows database downloaded the edit and retained the folder, exact dynamic definitions, emoji, style ranges and alignment. Both diagnostic revisions were moved to Drive trash. This test invoked the sync modules directly. It did not test background scheduling, Chrome storage persistence or paste rendering.

### Timed integration check, 2026-12-17

A second isolated test used a new discovery tag and real Drive. The WPF minute timer from the desktop build ran five times in a diagnostic host with the editor closed. Its background worker uploaded four synthetic rows. A Chrome extension diagnostic page used chrome.alarms at a one-minute interval, the installed extension identity and the Chrome sync adapter with an isolated memory store. The first alarm read the Windows sample and staged a plain edit. The next uploaded it. The third Windows tick downloaded it without a manual sync. The original SQLite database was verified before another download. A fresh SQLite database independently matched the folder, plain edit, rich spans, dynamic definitions and combined row. Both diagnostic revisions went to Drive trash.

This covers the Free projection before the subscription integration. It does not cover alarm delivery to a suspended production service worker, persisted Chrome storage, the five-second change alarm or an actual paid account. Repeat these on release builds before distribution.

### Sleeping worker and Chrome overlap check, 2026-12-19

Chrome showed 1.0.0 without alarms after a developer reload, even though the source manifest was 1.0.5. Loading the unpacked source folder explicitly activated the module worker and alarms. Check the version after a reload.

With no BRNV tabs, popups or side panels, two diagnostic alarms 60 seconds apart each observed a fresh worker instance. The worker used the Chrome sync adapter, session storage isolated from the main library, a unique discovery tag and real Drive. It read the Windows sample, staged a plain edit and uploaded it on the next wake. The Windows timer received the edit. The original and a clean SQLite library retained the folder, dynamic fields and formatting. Both temporary revisions were moved to trash. The diagnostic listener was removed. This did not test a completely closed browser or persistence of the normal library in chrome.storage.sync.

A signed test Pro fixture in a Chrome textarea ran the content script with a synthetic library. Injected test keystrokes are ignored by Windows, so the harness replayed a pending match into the real desktop engine against the focused test field. Before the fix a replacement ending in its trigger expanded three times. After the fix the Windows-only control inserted once, and the shared plain, Pro cursor and suffix cases each inserted once in Chrome with zero additional Windows inserts. The guard compares up to 24 literal UTF-16 units before an overlapping trigger. It cannot disambiguate arbitrary dynamic answers, exact pre-existing matches or slow browser editors in all cases. Physical typing, prompts and third-party rich editors remain manual checks.
