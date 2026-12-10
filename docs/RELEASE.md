# Release preparation

Current version: **0.3.12**, unsigned local preview. It is not the final 1.0 release and is not submitted to Microsoft Store.

## Changes

- Pointer selection no longer automatically scrolls a partially visible card into view and hides the first card. Keyboard navigation still reveals focused cards. The virtualized list now scrolls in pixels.

- Fixed unstable shortcut-row identity during multi-selection: mutable view rows now use reference identity instead of record equality/hashing that changed with checkbox state or subscriptions.
- In selection mode, accented card borders reflect marked rows rather than the last single-selection focus. Added a targeted three-row WPF regression check to CI.


- Library filters and selection controls share 44-unit heights and equal vertical margins, including Favorites.
- Folders now support selection mode, Select all/Ctrl+A, Escape to leave selection, bulk pin/unpin and confirmed bulk deletion. Pinned folders sort first and display an accented pin action. Deleting folders retains their shortcuts in All shortcuts.
- Folder pin state is an additive optional boolean in existing category JSON (default false for older records). Existing database tables/schema remain unchanged; native JSON export and backups preserve the field.


- Selection is now an explicit mode: Select shows checkboxes and bulk actions, Cancel/Escape clears and hides them. Cards toggle selection in this mode; normal clicks still edit outside it. Ctrl+A enters selection mode.
- Centered the checkbox mark, standardized toolbar button height to 42, clarified the Ukrainian folder action, and right-aligned the selection count.


- Escape returns from a shortcut editor to its source list/folder, asking before discarding changes. Folder forms and import review also support Escape; focused dropdowns handle Escape first. Cancel in the shortcut editor uses the same guarded return path.
- Added per-shortcut selection checkboxes, Select all (Ctrl+A outside text fields), selection count, Clear selection, bulk deletion with count confirmation, and bulk move to a chosen folder. Select all applies to the visible filtered list; hidden results are never implicitly included. Ctrl+click also toggles a card's selection.
- Selection survives data refreshes for visible records; changing pages clears it. Bulk deletion validates all IDs and commits tombstones/revisions atomically. Both bulk actions reload the expansion engine.

- Removed Russian satellite resources from future publish outputs and added a packaging guard. BRNV has no Russian UI locale; the old `ru` directory came from the bundled .NET Windows desktop runtime.
- Expansion safety now validates focused UI Automation element ancestry against the active native window instead of requiring its process ID to equal the main-window process. This supports renderer-hosted fields while still rejecting password, disabled, excluded and unidentifiable targets. First-provider initialization gets up to two seconds; new typing or focus changes still cancel insertion.
- This fixes a compatibility gate, not a guarantee of delivery into every app. Chrome and Codex physical-keyboard expansion still require manual verification; injected automation input is intentionally ignored by the hook.

- Minimum window height is now 500 logical pixels; initial size is bounded by the primary working area where it meets the 900x500 minimum. Sidebar labels and settings-card headings wrap when space is constrained.
- Explicit PerMonitorV2 DPI declaration (with PerMonitor fallback). Physical mixed-DPI monitor testing remains a release gate.
- Added an isolated Windows layout-check executable and CI step covering all 11 languages, short/normal windows, essential save-button bounds, editor scrolling and statistics columns. It renders synthetic pages at 125/150/200%; it does not change Windows display settings.

- Narrow windows use smaller page margins and move shortcut actions below the name. Statistics cards adapt their column count; the sidebar can scroll when height is constrained. Headers wrap instead of clipping.
- Added future Free/Pro/Business policy, account/workspace and verified-entitlement contracts. Free basic synchronization is the agreed target; all shipped features remain unrestricted. No cloud or billing service is activated. See MONETIZATION.md.

- Save Settings is pinned in the fixed page header and acts as the default Enter action on Settings. Save buttons in editors and the final import confirmation also use the WPF default action; multiline text keeps Enter for newlines.
- Escape returns from an open folder to Folders. Focused controls handle Escape first so an open dropdown can close without navigating away.

- The folder Back button now sits to the left of the folder heading; it is no longer in the filter/action row.
- Added a repeatable 300-shortcut lifecycle stress test using an isolated on-disk database, Unicode, long whitespace, large multiline content, search/filter, trigger matching, JSON/CSV round trips and backup recovery.

- Settings now owns import/export: choose all shortcuts or an individual folder, choose JSON or CSV, then import or export. Folder-page exchange buttons have been removed.
- Import keeps source folders when all shortcuts is selected, or maps reviewed records into the selected destination. It still rejects conflicts instead of silently overwriting records.
- Favorite shortcuts use a filled accent-colored star on the favorite button. The extra star below the text has been removed.

## Build a portable preview

On Windows with the .NET 10 SDK, run `./packaging/Build-Portable.ps1`. It verifies application/package versions, builds, tests, publishes self-contained win-x64 binaries into a fresh staging directory and produces a versioned ZIP plus SHA-256 in `artifacts`. README, privacy information and these release notes are included. Only the script's own staging directory is removed. No signing keys, real user data, account configuration or Store identity are needed. The checksum detects file changes; it is not a digital signature or publisher authentication.

Extract to a user-writable directory and run Brnv.Desktop.exe. Exit the old process from its tray menu before replacing binaries. Local data stays in the existing per-user data directory. Back up the library before updating or rolling back; an old version must never open a future database schema. Do not copy databases into the distributed ZIP.

## Gates before a public release

- [ ] Complete the Windows 10/11 application matrix, keyboard-layout, focus, password-field, clipboard, tray and startup checks in WINDOWS-TESTING.md.
- [ ] Complete native import/export/backup/restore round trips on an isolated test profile; test a real upgrade and rollback using disposable data.
- [ ] Review accessibility, high DPI, light/dark/system themes and translations with native speakers.
- [ ] Measure startup, idle memory/CPU, hook behavior and large imports; address UI blocking for large files.
- [ ] Review final branding and privacy policy; configure an authorized signing identity before signed distribution.
- [ ] Last stage: implement and verify optional Google sign-in and cross-device/extension synchronization, as required for the intended full release. Shared OAuth app-data access remains unverified.
- [ ] Last stage: real Store publisher identity, packaged startup integration and signed MSIX install/update/uninstall/certification checks. No submission yet.

No live analytics or cloud transport is enabled. All implemented local functionality remains free and offline. Automated tests are necessary but do not establish native compatibility or Store certification.
