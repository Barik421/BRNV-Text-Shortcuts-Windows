# Windows verification checklist

## Team insertion check, 2026-12-20

An isolated native test used a serialized team template and prefilled trigger, fed the matcher and invoked the Windows expansion path with automated answers in the BRNV prompt. Hardware typing, live account sync, browser extensions and third-party web editors remain separate checks.

- A new Word document received the Ukrainian name, emoji, dropdown replacement, amount, date, time and custom code once. Word reported bold, italic, underline, yellow shading, centered first paragraph and right-aligned second paragraph. After the inline paste fix, all three cases had exactly two paragraphs. The cursor landed before the final punctuation with an internal marker, and before the existing suffix with either an end marker or no marker. The suffix survived both centered and right-aligned endings. Alignment applies to the whole paragraph. If Word rejects native object access, the final paragraph can inherit destination alignment.
- A local Chrome contenteditable received the same fields, styles, alignment and cursor position. A textarea received plain text and the expected cursor position. The rich case also passed with the expansion engine running before Chrome launched.

Record Windows build, application versions, keyboard layout, insertion strategy and actual result for each manual run. Empty checkboxes mean **not verified**, not passed. Use synthetic data, never passwords or real customer information.

## Automated checks

Core/storage tests cover immediate and delimiter matching, prefix overlaps, disabled and injected input, partial words, focus reset, duplicates, Unicode statistics, consent and property allowlisting, free access, CRUD/tombstones, schema initialization, import/export/conflicts/atomicity, settings, per-device usage and database backup/restore. Build and test results for this implementation are summarized in the task delivery; CI must rerun on each change.

## Native expansion matrix

- [ ] Windows 10 and Windows 11 standard-user sessions.
- [ ] Notepad; Chrome; Edge; Firefox; Word; Outlook; Telegram; Slack; Discord (record versions separately).
- [ ] Immediate `;hello`, delimiter mode and overlapping `;a`/`;ab`; disabled shortcut; case sensitivity and mid-word nonmatch.
- [ ] English and Ukrainian layouts, Shift/Caps Lock, non-US punctuation, dead keys, AltGr and IME. Record unsupported cases.
- [ ] Multiline LF/CRLF, Unicode/emoji replacements, very long text and rapid typing during safety check.
- [ ] Keyboard navigation, mouse caret movement, focus changes in one window and between applications, selection changes.
- [ ] Ctrl/Cmd-equivalent editing chords, Alt/Windows shortcuts, held keys, no recursive expansion.
- [ ] Excluded apps, password fields exposing IsPassword, custom password fields and unavailable UI Automation.
- [ ] Elevated target refuses insertion; no privilege prompt or bypass. Secure desktop never receives expansion.
- [ ] Insertion failure/partial failure reports a generic warning and does not fabricate a verified delivery.
- [ ] Clipboard path: plain/rich/image/delayed clipboard, locked clipboard, slow consumers, clipboard changed by another app during paste; history/manager side effects.

## Lifecycle and user interface

- [ ] Tray Open/Pause/Settings/Exit, double-click, close/minimize behavior and second-instance launch.
- [ ] Pause hotkey collision/change, pause state label and hook cleanup after exit.
- [ ] Startup enable/disable and sign-in for unpackaged executable in stable location; packaged StartupTask after implemented.
- [ ] Light/dark/system changes, English/Ukrainian/system fallback, resizing, 100/150/200% DPI, keyboard-only navigation and screen reader.
- [ ] CRUD, duplicate conflict feedback, category/folder selection, favorites/recent/search/sorting/status filters.
- [ ] Statistics after successful insertion, daily/weekly/monthly bins, estimate settings, reset confirmation and persistence.
- [ ] JSON malformed/unsupported/duplicate/conflicting imports preserve current data; export roundtrip; backup/restore/recovery copy.
- [ ] Network disconnected; no account/analytics configuration; consent withdrawal; no outbound app traffic.
- [ ] Corrupt database preserved on startup failure, no automatic empty-library overwrite.

## Release checks

- [ ] Startup time, idle CPU/memory and hook latency under 10,000+ shortcuts; large import responsiveness.
- [ ] Signed MSIX install/update/uninstall and data retention, correct real publisher and branding.
- [ ] Verified desktop/extension OAuth data sharing, real authentication and sync before full public release.

## Import/export 0.3.0 verification

- [x] Release build: zero warnings/errors; 80 automated tests passed on Windows.
- [x] Local parser check of both supplied export structures: 28 JSON and 48 CSV records recognized; one invalid record per file retained for review. Actual content was not imported into the working library or committed.
- [x] Published application opens and Settings displays version 0.3.0 and JSON / CSV actions; file picker offers both extensions.
- [ ] Complete native preview edit/exclude/cancel and export-picker round trip. UI automation could not reliably target the owned file dialog; it was cancelled without importing data. Core round trips and transactional conflict rejection are covered by automated tests.

## Folder exchange 0.3.1 verification

- [x] Release build without warnings/errors; 84 automated tests passed on Windows.
- [x] Tests cover scoped folder export, empty-folder JSON transfer, destination mapping without source mutation, repeat import and atomic rejection of conflicting existing records.
- [x] Published Windows UI: Folders page shows import/export actions and separate JSON/CSV export choices.
- [ ] Complete native file save/import round trip and destination preview cancellation. No real library content was imported or exported during this check.

## Settings and release preparation 0.3.2

- [x] Release build: zero warnings/errors; all 84 automated tests passed on Windows.
- [x] NuGet vulnerability query, including transitive dependencies: none reported by the configured nuget.org source at verification time.
- [x] Portable build script completed; ZIP contains executable, README, privacy and release notes; SHA-256 verified and no database/backup entries found.
- [x] Native Windows UI: favorite has filled red button star, nonfavorites have outline stars, duplicate lower star removed.
- [x] Native Windows UI: Settings shows all-shortcuts/folder selector, separate format selector and actions; folder dropdown opens with available folders.
- [ ] Native import/export submission and full Windows compatibility matrix remain release gates. This visual check did not modify shortcut records.

## Back navigation and stress test 0.3.3

- [x] Windows native UI: Back is left of the folder heading; clicking it returns to Folders and hides the header Back button.
- [x] Release build without warnings/errors; 85 automated tests passed, including the isolated 300-shortcut lifecycle stress test. See STRESS-300.md for measurements and limits.
- [x] Portable ZIP and checksum produced; existing local build folders updated.
- [ ] Reverse import into external expander products remains unverified; BRNV JSON export is not their JSON schema.

## Fixed header and keyboard actions 0.3.4

- [x] Release build without warnings/errors; all 85 automated tests passed.
- [x] Native Windows: Escape from an open folder returned to Folders.
- [x] Native Windows: Save Settings stays in the page header at the top and after scrolling to the bottom; no duplicate footer save button.
- [x] Native Windows: Enter from the empty shortcut name field invoked Save validation without creating a record. Enter in the replacement editor added a newline; the synthetic draft was cancelled.
- [ ] Native successful Settings save via Enter, final import via Enter, and dropdown Escape precedence still need dedicated interaction checks.
## Responsive layout and future plans 0.3.5

- [x] Release build: zero warnings/errors; 88 automated tests passed, including free basic-sync policy, quota overflow and account/workspace role boundaries.
- [x] Isolated WPF rendering on Windows with synthetic data: library, statistics, settings and editor at 900x620 and 1200x820 logical window sizes, Ukrainian/light theme. Narrow card actions occupy a separate row; settings header Save and editor footer remain visible. This was a layout/render check, not an end-to-end interaction test.
- [ ] Physical high-DPI monitors (125%, 150%, 200%), mixed-DPI monitor changes, all translations and dark-theme responsive screenshots still require verification. Rendering at 96 DPI does not establish those results.
- [ ] Real authentication, cross-platform sync, purchase verification, account switching and corporate authorization are not implemented or tested end to end.

## Display checks 0.3.6

- [x] Release build: zero warnings/errors; 88 unit tests passed.
- [x] Isolated Windows WPF checks: 88 layout cases across all 11 languages at 900x500 and 1200x820; 24 Ukrainian/light-theme renders at 125/150/200%. Essential save actions, editor scrolling and statistics column counts checked automatically.
- [x] Inspected synthetic narrow-window screenshots; fixed clipped sidebar text and allowed settings-card headings to wrap.
- [ ] Physical Windows scale changes and mixed-DPI monitor transitions remain unverified. Render tests are not physical monitor tests. See DISPLAY-TESTING.md.

## Renderer-hosted inputs and distribution 0.3.7

- [x] Release build without warnings/errors; 91 tests passed, including window ancestry, password/disabled rejection and bounded traversal.
- [x] Clean self-contained publish and updated ui-update folder contain no ru directory. Removed stale Russian .NET satellite resources from existing build folders, leaving user data untouched.
- [x] User-reported physical-keyboard check: expansion worked in both Chrome and the Codex prompt after launching the updated 0.3.7 process. This is user confirmation, not an automated native-input test; it does not establish support for all fields or applications.
- [ ] Password fields, application exclusions, stale focus cancellation and first-accessibility-provider startup need native regression checks in those applications.

## Selection and Escape 0.3.8

- [x] Release build passed. 94-test suite passed before the additional rollback test; all four targeted SelectionTests subsequently passed, including SQLite rollback on an injected insert failure.
- [x] Isolated WPF check: Escape routed from the editor text field returns to its source folder; Select all updates checkboxes and clearing a checkbox updates selection. Layout matrix passed.
- [ ] Physical-keyboard Ctrl+A, dropdown Escape precedence and dirty-draft confirmation still require manual verification. Ctrl+A should select shortcuts only outside text fields.
- Bulk actions apply to marked visible records. Filtering drops hidden selection; switching pages clears it. Deletion confirms the count and commits tombstones atomically; moving preserves identity.

## Selection mode 0.3.9

- [x] Release build without warnings/errors; five targeted selection tests passed. No full locale/layout matrix was rerun for this UI adjustment.
- [x] Targeted WPF check: selection mode activation, 42-unit button height, select-all checkbox binding, clearing/hiding checkboxes on exit and clean-editor Escape return. Inspected Ukrainian selection-mode render.
- [ ] Physical keyboard interactions and other display/theme combinations remain manual checks.

## Folder selection and toolbar alignment 0.3.10

- [x] Release build without warnings/errors; seven targeted folder/shortcut selection tests passed. Checked pin persistence/order, legacy JSON compatibility, native export, invalid batch rejection and shortcut preservation on folder deletion.
- [x] Targeted WPF check: equal filter/button height and top position in All/Favorites; folder Select all, pin and unpin actions work against a synthetic database. Inspected folder-selection render.
- [ ] Physical-keyboard folder Ctrl+A/Escape and deletion-confirmation interaction remain manual checks. No full language/display matrix was rerun.

## Multi-selection identity 0.3.11

- [x] Reproduced the mutable-record identity defect with a failing hashed-lookup test before the fix; eight targeted selection/folder tests pass after replacing the view row with a reference-identity class.
- [x] Isolated WPF regression passes: preselect third row, mark first and second through checkbox bindings, invoke third-card mouse-up handler, then repeatedly change focus/toggle all three. Rows and marks remain intact; synthetic SQLite data is unchanged.
- [ ] Physical mouse reproduction on the user's library still needs user verification. The WPF harness dispatches test events and does not simulate physical input.

### 0.3.12 selection viewport regression

- Isolated WPF regression reproduced focus/BringIntoView moving the viewport by one item before the fix. The updated check covers pointer-request suppression, keyboard-request scrolling, three selected rows and intact synthetic storage. It does not simulate physical mouse input; confirmation in the user's window remains pending.
