# Personal Google Drive sync — local preview

## Verified on 12 December 2026

A live test used the Windows local-auto build, the unpacked BRNV Chrome extension 1.0.1 in the main profile, and the same Google test account. A fresh, disabled shortcut in Windows received a unique test value after both clients were connected. The extension observed that exact value, saved a different reply locally, and the Windows SQLite record then contained the exact reply. The complete round trip took 86 seconds with neither sync button pressed. This is one observation, not a latency guarantee. An earlier diagnostic run that manually started the Windows helper is excluded from that result.

Manual library and folder transfer and read/write access to the same synthetic Drive file were also observed. Parallel independent changes, incompatible edits, deletion and repeat sync were exercised against a simulated Drive API. Live concurrent offline edits, recovery after revoked access, large libraries and a second physical computer still need testing.

## Connect and use the local builds

1. Launch the local Windows build with `tools/DriveProbe/Start-LocalSync.ps1`. The current development launcher expects the locally built desktop executable and DriveProbe helper under `artifacts/local-conflicts`, the local .NET runtime, Node.js under Program Files, and the developer's desktop OAuth client configuration outside the repository. This setup is for development. End users should only have to sign in.
2. Load the local extension from `artifacts/extension-source` in the intended Chrome profile. On the extension details page verify version 1.0.1. The tested manifest uses a module service worker and the storage, identity and alarms permissions. Version 1.0.0 lacks the background sync worker. Refreshing a settings tab can show new controls while Chrome still runs the old manifest. Reload the extension itself and verify the version.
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
| Shortcuts do not expand in a Chrome profile | The local Windows launcher delegates expansion in every Chrome process to the extension to prevent double insertion. Check that the extension is installed and enabled in that profile and can run on the page. |

## Configuration and release boundary

The Google project is brnv-text-shortcuts. Drive API is enabled. The public Windows client ID is 438456051592-rrs57v395f3a1jqb016krpk5msaqb643.apps.googleusercontent.com. The public Chrome client ID is 438456051592-dmvm744jkdq1ivilq9pae7ou5ocp3ijr.apps.googleusercontent.com for extension gknleebgchfajpjiijjmbbikfpdabmon. Keep authorization codes, tokens, private client configuration and real library contents out of logs and source control.

These results apply to the local test builds. Public OAuth rollout, production packaging, sign-out/account switching, conflict resolution and Store publication remain open. Google documents the [per-file scope](https://developers.google.com/workspace/drive/api/guides/api-specific-auth) and [test audience restrictions](https://support.google.com/cloud/answer/15549945?hl=en).
