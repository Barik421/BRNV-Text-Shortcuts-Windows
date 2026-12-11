# Roadmap

## Current priority — reliable local use and personal sync

The local Windows baseline is usable. The next product milestone is optional personal synchronization through the user's Google Drive, while local use remains free and independent of an account. Microsoft Store publication and billing remain later work. Do not display account or sync controls until they work end to end.

- [x] Align the desktop with the extension's red accent, rounded cards and soft light/dark surfaces.
- [x] Use “шорткат” throughout the Ukrainian interface.
- [x] Keep theme selection in Settings and icon actions on each shortcut.
- [x] Remove account navigation until it has real functionality; keep pause in tray/settings rather than a large sidebar button.
- [x] Replace default WPF inputs with consistently themed controls and grouped settings cards.
- [x] Add metric cards and animated usage charts for 7 days, 30 days, 8 weeks and 12 months; retain real zero-data states.
- [x] Compact shortcut editor with a fixed action footer; stronger button outlines and reduced-motion-aware transitions.
- [x] Rename categories to folders, add the Chrome Web Store link, and share quick actions between the themed tray menu and header.

## Phase 1 — implemented development baseline

- [x] Portable core, WPF desktop and SQLite storage projects; localized light/dark/system UI.
- [x] Shortcut CRUD, duplication, enable/favorite, search/sort/status filters, persistent folder filtering, in-window editing.
- [x] Flat folder creation, bulk assignment and per-card move actions; legacy parent metadata preserved.
- [x] Global prefix matching, Unicode/clipboard insertion, exclusions, focus/mouse resets, pause hotkey and tray lifecycle.
- [x] JSON import/export; transactional local saves; schema v1 initialization; online backup/restore.
- [x] CSV import/export and version-7 folders/snippets JSON adapter; external import review, editable selection and safe conflict rejection.
- [x] Device/day usage counters, estimated characters/minutes, local usage charts and reset.
- [x] No-op analytics with consent and strict event/property allowlists; unavailable cloud providers; free entitlement abstraction.
- [x] Core/storage automated tests, Windows CI, documentation and MSIX preparation files.

## Phase 1 hardening — before a public preview

- [x] Central Settings folder/format selection for import/export; favorite state on the filled star button.
- [x] Reproducible portable ZIP preparation with build/test gates, version consistency check, SHA-256 and release/privacy documentation; CI publishes ZIP and test reports.
- [ ] Complete remaining release gates in [RELEASE.md](docs/RELEASE.md); the app remains an unsigned preview.

- [ ] Execute the full native compatibility matrix on Windows 10 and 11. Automated core tests do not establish native compatibility.
- [ ] Profile startup, memory, hook duration and large-library search/import. Move heavy repository operations off the dispatcher using serialized ownership.
- [ ] Expand native regression harness for focus/caret changes, high-rate typing, clipboard managers, non-US layouts and partial SendInput failure.
- [x] Add folder rename/delete; shortcuts are retained without a folder and legacy children are detached.
- [ ] Accessibility/screen-reader review, high-contrast mode, display scaling and native-speaker review of all eleven locales.
- [x] Optional daily local automatic backups, two-copy retention, status and direct restore.
- [ ] Guided recovery UI for databases that cannot open.

## Phase 2 — personal cloud functionality (in preparation)

- [x] Create the Google Cloud project, enable Drive API, configure External/Testing OAuth with one test user, create separate Windows and Chrome clients, and allow only `drive.file`. See [CLOUD.md](docs/CLOUD.md).
- [ ] Verify desktop/extension OAuth app compatibility and shared schema with authorized test accounts; do not modify the extension without separate permission.
- [ ] Google system-browser OAuth with PKCE/state, least scopes, secure Windows token storage, account switching isolation and sign-out.
- [ ] Test whether both clients can create, find, read and update the same synthetic Drive file. Choose a verified per-file strategy; do not assume `appDataFolder` or `drive.file` is shared across OAuth clients.
- [ ] Replace the unavailable sync provider with the verified Drive transport and a versioned cross-platform library format.
- [ ] Revision ancestry, tombstones, optimistic concurrency, retry, conflict UI, and reset epochs for optional statistics sync.
- [ ] PostHog EU provider after configuration, explicit consent, bounded daily aggregation and withdrawal cancellation tests.

## Competitive feature gaps — after reliable personal sync

The comparison covers [TextExpander](https://textexpander.com/learn/using/searching-snippets/inline-search), [Text Blaze](https://blaze.today/docs/), [PhraseExpress](https://www.phraseexpress.com/), [espanso](https://espanso.org/docs/get-started/), [aText](https://trankynam.com/atext/) and [Beeftext](https://beeftext.org/). BRNV already covers plain-text expansion, folders, basic search, local statistics and import/export. These are candidate improvements, not shipped features or a commitment to copy every competitor feature.

### Next individual workflows

- [ ] Add a keyboard-driven search popup near the active caret so users can find and insert a shortcut without opening the main window (TextExpander inline search; Text Blaze assistant). Keep it compatible with app exclusions and sensitive fields.
- [ ] Add an editor preview and a safe way to repeat the last expansion when insertion failed or focus moved (TextExpander preview/replay). Never retain typed input history.
- [ ] Add simple templates with date/time and named input fields, including accessible prompts, cancellation and repeated values (TextExpander, Text Blaze and espanso). Keep plain-text shortcuts fast and unchanged.
- [ ] Evaluate multiple triggers per shortcut and per-folder trigger boundaries before adding them (espanso and Text Blaze). Preserve conflict detection and avoid accidental expansion inside words.

### Later advanced and team workflows

- [ ] Evaluate cursor positioning, snippet references, clipboard placeholders, choices and conditional sections behind explicit privacy and reliability checks (Text Blaze, PhraseExpress and espanso). Do not execute arbitrary scripts or page actions as part of basic expansion.
- [ ] Evaluate rich text, links, images and tables only after insertion compatibility is measured across Chrome, Word, Outlook and standard Windows fields (TextExpander, Text Blaze and aText).
- [ ] Design shared libraries with owner/editor/viewer roles, revision history and conflict resolution for Business; Google Drive personal files alone do not provide team authorization (Text Blaze and PhraseExpress).
- [ ] Consider optional template packs and spelling corrections without automatic monitoring of general typing (espanso and aText). Text-based suggestions or AI analysis of page context require a separate privacy design and explicit opt-in.

Keep unlimited local shortcuts and basic personal sync in Free. Advanced templates may fit Pro; shared libraries and administrative controls may fit Business. No limits or paid gates are active.

## Phase 3 — full public release (not ready)

- [ ] Functional Google sign-in and cross-device/extension synchronization.
- [ ] Complete compatibility/performance matrix and release security/privacy review.
- [ ] Final branding, executable icon, final privacy policy and release notes.
- [ ] Obtain real Store identity; packaged StartupTask integration; signed MSIX install/update/uninstall tests and Store certification review.
- [ ] No custom updater; use Store-managed updates. No Store submission has been performed.

## Phase 4 — future

macOS adapter, dynamic automation, shared libraries and team workspaces, optional Pro/Business entitlements and Microsoft Store purchases. All implemented features remain free in the initial release. Cross-platform purchase verification may require a centralized service; local flags cannot enforce paid licensing securely.
## Agreed future plans

Free includes unlimited local use and future basic cross-platform synchronization. Pro adds advanced capabilities; Business adds shared libraries and team administration. Core policy/contracts and tests are prepared; authentication, transport, account isolation and verified billing remain unfinished. See [MONETIZATION.md](docs/MONETIZATION.md). No paid limits are active.
