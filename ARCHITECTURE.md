# Architecture

## Modules and ownership

`Brnv.Core` is platform independent: records, settings, validation, prefix-tree matching, statistics math, authentication/sync/analytics/feature-access contracts. `Brnv.Storage` references Core and Microsoft.Data.Sqlite; a direct SQLitePCLRaw reference pins the patched native dependency. `Brnv.Desktop` composes services, owns WPF lifecycle and Windows APIs. `Brnv.Tests` runs without WPF.

The desktop uses a view model for observable library state, filters and shortcut operations. View code owns editor dialogs, navigation, settings presentation and charts. Service wiring is explicit in App; there is no reflection DI container. Settings use an editor draft and are committed on Save, while consent withdrawal acts immediately. Errors shown in UI are resource keys, never raw exception text. The application does not send exception messages or paths anywhere.

## Storage and migrations

SQLite `PRAGMA user_version=1` is the first transactional migration. Schema 2 adds `removed_folders` for local Trash metadata and member IDs. Deleted shortcut rows use Modified as their deletion time. Both expire after 30 days. Newer schema versions are refused. Other tables are `shortcuts`, `categories`, `settings`, and `usage`. Indexed shortcut metadata (`id`, `trigger`, `deleted`) supports identity and unique active triggers; versioned JSON bodies retain an extensible record model. Writes and usage updates are transactional. Database ownership is on the desktop dispatcher; heavy import/search work should move to a serialized background owner after profiling, not share a connection across threads.

Shortcut IDs are stable GUIDs, independent of trigger text. Records carry creation/modification timestamps, local revision, usage and deletion markers. Category parent IDs model folders. JSON archive version 1 includes nondeleted shortcuts and categories; it does not claim compatibility with the extension's existing format. Imports validate the entire incoming set before a transaction, reject duplicate IDs/triggers and category cycles, skip identical known content, reject conflicting IDs instead of overwriting edits, and zero imported usage counters. Deletions are retained locally and excluded from export/expansion.

Backup uses SQLite's online backup API. Restore checks SQLite integrity, schema and typed data before replacing the live database; UI creates a recovery copy first. A backup may contain deleted content and usage history. Failed-open databases are preserved for explicit recovery. Statistics and consent/device identity need separate handling when restoring to another installation. No automatic corruption repair is implemented.

## Matching and Windows insertion

An immutable-at-runtime prefix tree is rebuilt after library changes. Each key advances at most one edge. The matcher retains a tree node, not an ordinary input history. Matching is ordinal/case-sensitive; disabled/deleted shortcuts are absent. Immediate mode disallows prefix conflicts. Delimiter mode can distinguish `;a` from `;ab`. A failed candidate is discarded until whitespace or an input-context reset.

The low-level keyboard hook does bounded native translation (`ToUnicodeEx` with flag 4), candidate matching and dispatcher scheduling. No disk, network or UI Automation calls occur inside it. Windows foreground/focus events and mouse clicks/scroll clear candidates; keyboard shortcuts/navigation also reset state. Injected events are ignored, including our own SendInput output. A physical-event sequence cancels pending insertion if further input arrives. The implementation uses UI Automation on a worker with a timeout and at most one outstanding safety query, so an unresponsive provider cannot accumulate worker threads.

Insertion checks the target process, exclusion list, focused-element process/password flag, current foreground and event sequence. Unicode injection is default; optional clipboard paste captures/restores clipboard data only when its sequence still matches. Neither strategy bypasses elevated-process boundaries. Final delivery cannot be verified independently. Native check/injection is inherently subject to focus races, editor-specific deletion/grapheme behavior and slow clipboard consumers; these are release-test obligations, not guaranteed compatibility.

The tray keeps the process alive with `OnExplicitShutdown`. A local named mutex prevents duplicate instances. Hotkey registration uses Ctrl+Alt+F1–F12 and no-repeat. HKCU Run is used only for the unpackaged development build. Hooks, tray menu, hotkey, system-theme listener, mutex and database are disposed on explicit exit. System theme changes are event-driven, not polled.

## Statistics and synchronization preparation

Usage events update the shortcut counter plus `(device, local day)` totals in one transaction. Characters saved count Unicode scalars, clamp at zero, and time is an explicitly labeled estimate. Charts group the last seven days, eight Monday-start weeks and twelve calendar months. Reset deletes daily aggregates and clears shortcut counters. JSON import never increments usage.

Future sync should merge per-device monotonically increasing counters by maximum, not add repeated snapshots. Add reset epochs, per-shortcut/device counters and device-incarnation handling before shipping stats sync. Current `Revision` and timestamps alone are insufficient to resolve concurrent offline edits: add base revisions/ancestry, account namespaces, explicit conflicts and tested tombstone retention. Keep device preferences (startup, exclusions and hotkey) local. The default provider reports unavailable. The local desktop preview launches DriveProbe from Settings or a timer. It shares the snapshot and merge protocol with the Chrome worker. See [the active sync protocol](docs/CLOUD.md).

## Analytics and extensions

`IAnalyticsService` is replaceable; `PrivateAnalytics` implements a no-op with a consent gate, known event names and numeric-only property sanitization. `AnalyticsOptions` models optional endpoint/public-token configuration; no transport reads it or sends data. No analytics credentials are needed. Future event aggregation and transport must use an independent installation ID, never Google identity or shortcut content.

`IAuthenticationService` honestly reports unavailable. No login button pretends to authenticate. `IFeatureAccessService` grants every feature. Future Store billing stays independent of Google auth and sync. Local entitlement flags are not secure license proof; cross-platform purchases may require a centralized verification service. Dynamic variables, cursor positions, rich text and clipboard placeholders are deferred until native text insertion is validated; introduce a pure template rendering stage before insertion rather than embedding automation in hooks.

## Versioning and release

Assembly version is centralized in Directory.Build.props; package template version must move with release version. Locale files are embedded JSON resources with English fallback. UI colors and control styles live in Theme.xaml. MSIX has explicit unresolved identity placeholders and cannot represent a real publisher until supplied. No signing or Store submission occurs in CI.

## Automatic local backups

Settings.AutomaticBackups defaults true for new settings and JSON missing that field; explicit false values are preserved. Settings.NumberShortcuts defaults false and only affects the visible row labels after sorting/filtering, never persisted shortcut names. Desktop schedules a background check at startup, after settings save and hourly. Storage.AutomaticBackupService owns its own read-only, non-pooled SQLite source connection per job; it never shares the UI Repository connection across threads. Checks within a service instance are serialized. A completed copy at least 24 hours old makes another due; clock rollback does not cause repeated copies.

Each job writes a uniquely named partial file, uses SQLite online backup, checks integrity, closes connections and renames within the same directory. Only then are automatic copies older than the newest two removed. Only strictly named auto-UTCtimestamp-GUID.brnvbackup files in the automatic backup directory are eligible; manual/recovery copies and incomplete files are excluded. Incomplete files left by a process crash are ignored. Errors return a generic failure status, never exception details or paths. No network is used.

The desktop awaits any in-flight copy before restore, suspends scheduling after successful restore until restart, and waits for an active job on ordinary application exit. Disabling prevents future jobs; one already running completes. Restore uses the existing validation, identity preservation and pre-restore recovery backup. The list and last successful timestamp come from completed copy filenames. Startup recovery when the primary database cannot open is still future work.

## Single-instance activation

A session-local mutex guards the database/UI instance. Abandoned mutex ownership can be recovered. A second interactive launch connects to a current-user-only named pipe scoped to the Windows session, receives the primary PID, grants foreground activation and requests Open with a single byte. No command-line data, file paths or text are transferred. The primary dispatcher restores the existing window and tray, preserving its page/editor state. Startup-mode duplicates exit quietly; failed activation has a bounded timeout. The listener is cancelled at shutdown. TaskbarCreated re-registers the tray icon after Explorer restarts.

## External shortcut exchange

`ShortcutExchange` in Core reads documented external formats into an editable `ImportPreview`. Desktop collects review changes, then passes a validated native archive through the existing transactional repository importer. No separate database write path or cloud transport is introduced. External records without IDs receive deterministic namespace hashes of triggers; folder names reuse unique existing matches. Conflicting identities or duplicate triggers are rejected, not merged. BRNV CSV preserves record IDs while names, text, flags and folder names round-trip; native JSON remains the library exchange format and SQLite backups remain full recovery artifacts. See docs/IMPORT-EXPORT.md for supported schemas and conversion limits.
## Monetization evolution

See [the plan and account design](docs/MONETIZATION.md). Portable Core contracts describe Free/Pro/Business, free basic synchronization, account-scoped entitlements, workspace roles and optional cloud/team allowances. LibraryAccess filters personal expansion and quick search locally using the authenticated desktop grant. Team authorization stays on the Worker.

## Desktop platforms and Chrome discovery

The Chrome popup reads local product entries from shared/desktop.js. A visible platform with no public HTTPS download URL renders a non-interactive preview. Windows is visible. macOS stays hidden until a build exists. No extra Chrome permissions or network calls are needed for discovery.

Future macOS work should reuse Brnv.Core template parsing, formatting spans, trigger rules and Brnv.Storage data access. Implement a separate native editor, clipboard bridge, accessibility and input adapter and secure token storage. Keep the shared library protocol independent of platform UI. Chrome skips desktop template triggers locally. Drive preservation of desktop-only formatting across body changes remains a release gate.

## Optional account authority

The [Cloudflare Worker and D1 service](backend/README.md) resolves Google identities to BRNV IDs and calculates Free, Pro or Business access from private subscription snapshots. The desktop free provider remains active. Drive sync has no dependency on this service.

### Daily activity

DailyActivity uses a dedicated cookie-free HTTP client and never sends the general event stream. The Chrome worker uses a separate local opt-in ID. Both report successful expansion days only. The original optional analytics abstraction remains dormant. See PRIVACY.md.

### Desktop portability

A verified Google subject identifies one account across Windows and future macOS clients. OAuth audiences distinguish desktop platforms without separate subscription or team records. The owner dashboard uses independent opt-in installation reports, never account login as a proxy for activity. See backend/README.md for the macOS activation checklist.
