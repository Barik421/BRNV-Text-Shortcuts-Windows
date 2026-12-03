# Validation record — 2026-12-01

## Folder workflow and localization — 2026-12-02

- Release build: zero warnings/errors; 34 tests passed. New coverage checks atomic folder creation/assignment, invalid selection rollback, content/usage preservation, unique trimmed names and preservation of old parent metadata.
- All eleven locales have the same 129 nonempty keys. Locale resolution tests cover regional German, Portuguese, Ukrainian, Simplified Chinese and unsupported/Russian fallback to English. Locale tests compile the same portable localization source and embed the production JSON resources.
- Observed folder-specific title and Folders navigation selection, the existing-shortcut picker, Cancel returning to that folder, and the current folder preselected when creating a shortcut from it. Observed the removal of the header theme button. Existing user shortcuts were not changed during these UI checks.
- Native-speaker review, long-text layout checks across every locale and all display scales remain pending. Passing resource tests does not establish linguistic quality or Windows input compatibility.

## Statistics and interaction follow-up

- Release solution build passed with zero warnings/errors; 24 tests passed, including four new date-series tests (multiple devices, gap filling, future exclusion, leap day, Monday weeks and year boundaries).
- Self-contained win-x64 publish passed. English/Ukrainian resources have matching sets of 121 keys.
- Observed dark-theme metric cards, 7/30-day chart switching, corrected 30-day date labels, folder terminology and Chrome button.
- Observed compact editor with all fields and switches visible, fixed Save/Cancel footer and dark title bar; canceled without saving test records.
- Observed themed header quick menu and successfully navigated to Statistics through it. The selected sidebar item followed that navigation.
- Native notification-area opening/dismissal of the newly rendered tray menu still needs manual verification, including DPI/multiple monitors. Nonzero bar animation, screen-reader behavior and reduced-motion settings need a manual check. Pure aggregation is covered by automated tests; no fake usage was written to the real database.
- No additional physical-keyboard expansion compatibility is claimed. Google, cloud and Store work remain deferred.

## Desktop redesign follow-up

- Release build: zero warnings/errors; all 20 existing tests passed again.
- Self-contained win-x64 publish refreshed with the redesigned interface.
- Observed dark/light theme switching from the header without restart, themed menu, corrected dropdown labels, grouped settings, switches, slim scrollbar and native dark title bar.
- English and Ukrainian resource keys match (109 each); Ukrainian shortcut terminology changed to “шорткат”.
- Compared visual tokens and icon source with the owner's extension at revision 6801b4200e0da45073dd18bbd601c5ef9c7fec3c.
- This follow-up does not establish additional native text-expansion compatibility.

The remainder below records the original implementation checks before this redesign and before the first GitHub upload.

## Build and publish

Executed on this Windows workstation using a workspace-local Microsoft .NET SDK 10.0.404 / runtime 10.0.15:

- Release solution build: passed, zero warnings and zero errors.
- Self-contained win-x64 publish: passed; output is `artifacts/win-x64/Brnv.Desktop.exe`.
- NuGet restore/audit: passed after upgrading Microsoft.Data.Sqlite to 10.0.15 and explicitly pinning SQLitePCLRaw.bundle_e_sqlite3 2.1.14. The initial 2.1.11 native dependency produced a high-severity audit warning and was replaced, not suppressed.

## Automated tests

20/20 tests passed. Coverage includes matching, overlaps, injected-input rejection, disabled/partial triggers, duplicate validation, Unicode savings estimates, consent/sanitization, free access, CRUD, schema initialization/rejection, import/export/atomicity/conflicts, backup/restore, malformed backups, device identity preservation, consent clearing on restore, settings and statistics. The newer-schema test exposed a constructor connection leak, which was fixed before the passing run.

English and Ukrainian resources each contain the same 93 keys; key parity was checked.

## UI smoke checks actually performed

- Launched the self-contained executable and observed the WPF main window.
- Observed system-language selection to Ukrainian, sidebar, library controls and empty library.
- Opened the shortcut editor; submitted an empty editor and observed localized validation without saving a shortcut; canceled the editor.
- Opened Statistics and observed zero-valued totals and daily/weekly/monthly bins.
- Corrected main-window style inheritance and primary-button text contrast; relaunched and visually confirmed the corrected window and placeholder application icon.

No real user shortcuts, customer content or credentials were used. The smoke check created an empty per-user local database and default preferences. No startup registration or analytics consent was enabled.

## Not verified

Physical-keyboard global expansion in target applications, all keyboard layouts, real password-field behavior, clipboard preservation under third-party managers, startup/sign-in, native tray shutdown behavior, Windows 10 coverage, signed MSIX, Store certification, performance budgets and cloud integrations remain unverified. Computer-use keystrokes are injected and deliberately ignored by the engine, so they cannot establish real-keyboard expansion compatibility. Follow WINDOWS-TESTING.md before release.

The GitHub workflow is configured but has not been run on GitHub in this session. No commits, pushes, Store submissions or extension-repository modifications were performed.

## UI polish — 2026-12-03
- Release build and all 34 automated tests passed; localization key parity includes DisabledStatus.
- Power action moved last; library slogan hidden; search uses one outer focus border.
- Tray renderer now centers text and images against the same row bounds.
- Visual verification of this revision remains pending: the running tray instance locked the default publish directory. A separate self-contained build is available under artifacts/ui-update.


## Automatic backups — 2026-12-03

- Release build passed with zero warnings/errors; all 55 tests passed. Nine new tests cover opt-in/default-off preferences, daily scheduling with a supplied clock, seven-copy retention, manual/recovery/unrecognized-file preservation, concurrent checks, failure preservation and retry, missing source, blocked destination, clock rollback and restored content/identity.
- Self-contained Windows publish passed to artifacts/auto-backups. Observed the Ukrainian dark-theme Settings block: toggle, policy, disabled/no-copy status, disabled empty restore picker and Save Settings at the bottom. No real user backup/restore or privacy/settings change was performed during this UI review.
- The 24-hour schedule was tested through supplied timestamps, not a 24-hour Windows soak. Actual disk-full and forced power-loss scenarios were not executed; tests use blocked destinations and unsupported source schemas. Background copy completion, pruning and failure behavior were exercised on temporary synthetic SQLite databases.
- Native long-running tray operation and every DPI/theme/locale remain subject to the Windows manual checklist.

## Simplified daily backup — 2026-12-03

- User-directed policy change: retain one latest automatic copy, updated when at least 24 hours old while the app runs. Previous copies are removed only after a new copy is successfully created and checked.
- Removed the automatic-copy picker and duplicate status text. Automatic backups have their own card with toggle, short explanation, last copy date and direct restore; manual file actions remain separate.
- Release build passed; 56 tests passed, including legacy seven-copy migration and failure preservation. This simplified UI has not yet been visually inspected in a running Windows session.

## Two daily copies and existing build locations — 2026-12-03

- Updated retention to the latest and previous daily copy. The interval remains 24 hours; old copies are removed only after successful creation and integrity verification. No copy-selection menu was reintroduced.
- Release build passed with zero warnings/errors and all 56 tests passed, including retention, legacy migration and failure preservation.

## Version 0.2.0 settings — 2026-12-03

- Release build passed with zero warnings/errors; 57 tests passed. Tests cover backup default-on with explicit opt-out preservation, numbering default-off/persistence, sorting/search/folder/favorites numbering and unchanged stored names. All eleven About translations use a version placeholder.
- Version is 0.2.0 in Directory.Build.props and 0.2.0.0 in the MSIX template; the Settings About label reads the assembly version.
- All five existing artifact folders were republished. Observed the numbering toggle off, About 0.2.0 and the Open backup folder button in the Ukrainian dark-theme UI.

## Single-instance activation — 2026-12-03

- Release build passed with zero warnings/errors; all 60 tests passed. Added current-user pipe tests for repeated activation, invalid clients and missing-server timeout.
- Observed on Windows: close-to-tray hid the window; launching the same executable restored the same window handle without an already-running dialog. Minimizing and launching another updated artifact path also restored the existing window; one Brnv.Desktop process remained.
- Registered TaskbarCreated handling to re-add the tray icon after Explorer restart. An actual Explorer restart was not executed.
- A test exposed pooled SQLite backup destination handles blocking retention of legacy files. Backup destinations now disable connection pooling; regression tests passed.
