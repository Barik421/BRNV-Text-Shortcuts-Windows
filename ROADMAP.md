# Roadmap

## Current priority — local Windows experience

Per the product owner's updated direction, finish the local application, interaction design and reliability first. Google sign-in, cloud synchronization and Microsoft Store publication are explicitly deferred to the final delivery stage. Do not start those integrations while local UX work remains.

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
- [ ] Complete remaining release gates in [RELEASE.md](docs/RELEASE.md); 0.3.2 remains an unsigned preview.

- [ ] Execute the full native compatibility matrix on Windows 10 and 11. Automated core tests do not establish native compatibility.
- [ ] Profile startup, memory, hook duration and large-library search/import. Move heavy repository operations off the dispatcher using serialized ownership.
- [ ] Expand native regression harness for focus/caret changes, high-rate typing, clipboard managers, non-US layouts and partial SendInput failure.
- [x] Add folder rename/delete; shortcuts are retained without a folder and legacy children are detached.
- [ ] Accessibility/screen-reader review, high-contrast mode, display scaling and native-speaker review of all eleven locales.
- [x] Optional daily local automatic backups, two-copy retention, status and direct restore.
- [ ] Guided recovery UI for databases that cannot open.

## Phase 2 — cloud functionality (not implemented)

- [ ] Verify desktop/extension OAuth app compatibility and shared schema with authorized test accounts; do not modify the extension without separate permission.
- [ ] Google system-browser OAuth with PKCE/state, least scopes, secure Windows token storage, account switching isolation and sign-out.
- [ ] Replace unavailable sync provider with verified Drive app-data provider or user-selected shared-file alternative.
- [ ] Revision ancestry, tombstones, optimistic concurrency, retry, conflict UI, and reset epochs for optional statistics sync.
- [ ] PostHog EU provider after configuration, explicit consent, bounded daily aggregation and withdrawal cancellation tests.
- [ ] Dynamic variable/template interfaces and accessibility-friendly placeholder prompts.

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
