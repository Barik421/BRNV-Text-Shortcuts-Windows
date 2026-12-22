# Roadmap

## Website and support — required before public launch

- [ ] Create one dedicated project mailbox for support and partnerships when the website domain is ready. Verify inbound delivery and replies before publishing the address.
- [ ] Publish the same address on the website and enable the Windows Support menu next to Profile. The menu is prepared but hidden until the address is confirmed.
- [ ] Check composing an email and copying the address without a configured mail client. Never attach account details, logs or shortcut content automatically.

## Product split for launch

- Windows is the full desktop editor and the intended paid product. Keep all features available in the current development build pending pricing and licensing decisions.
- Chrome stays lightweight and free. Prioritize plain shortcuts, folders, search, simple expansion and basic sync with the same Google account. Keep rich editing, clipboard fields, custom forms and advanced automation on desktop. No additional Chrome functionality in this change.
- Before a joint release, ensure Chrome skips unsupported templates and preserves desktop-only metadata when syncing. Verify concurrent edits, account switching and deletion recovery. Current Drive sync carries plain content only, so changing a body on another device can reset local formatting.
- [x] Windows editor imports supported HTML and RTF styles on paste.
- [ ] Verify native Word and browser copy/paste across representative documents before release.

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

## Phase 2 — personal Drive sync in local testing

- [x] Create the Google Cloud project, enable Drive API, configure External/Testing OAuth with one test user, create separate Windows and Chrome clients, and allow only `drive.file`. See [CLOUD.md](docs/CLOUD.md).
- [x] Verified Windows and the local Chrome extension can exchange a personal library under the same test account.
- [ ] Google system-browser OAuth with PKCE/state, least scopes, secure Windows token storage, account switching isolation and sign-out.
- [x] Windows created and read a synthetic Drive file. Local Chrome extension 1.0.1 read the same file by ID and matched its content in the user's main Chrome profile.
- [x] Verified automatic discovery and a live Windows → Chrome → Windows round trip without manual sync (86 seconds in one run). See [observations and limitations](docs/CLOUD.md).
- [ ] Verify simultaneous offline edits and recovery on real devices, including conflicting changes.
- [ ] Move the Google OAuth app beyond Testing before public rollout. With `drive.file`, test-user refresh tokens may expire after seven days; complete the required consent-screen publication/verification steps and test reauthorization.
- [ ] Package the locally tested transport for normal installation and retire the developer-only launcher and configuration.
- [ ] Revision ancestry, tombstones, optimistic concurrency, retry, conflict UI, and reset epochs for optional statistics sync.
- [ ] PostHog EU provider after configuration, explicit consent, bounded daily aggregation and withdrawal cancellation tests.

## Competitive opportunities — staged after reliable personal sync

This backlog compares official material from [TextExpander](https://textexpander.com/learn/using/snippets/advanced-snippet-elements), [Text Blaze](https://blaze.today/plans/), [PhraseExpress](https://www.phraseexpress.com/), [espanso](https://espanso.org/docs/get-started/), [aText](https://trankynam.com/atext/) and [Beeftext](https://beeftext.org/). BRNV already has plain-text expansion, folders, basic search, statistics and import/export. Items below are candidates requiring design and compatibility checks, not shipped features. Prefer coherent workflows over copying every control.

### Priority A — faster individual use

- [ ] Search and insert from a keyboard-driven popup near the caret without opening the main window (TextExpander inline search, Text Blaze assistant). Respect exclusions and sensitive fields; never retain general typing history.
- [ ] Let users capture selected text into a new shortcut only by an explicit action, with a preview before saving. Keep the selection local and never include it in analytics.
- [ ] Add a deterministic template preview and a safe manual retry of the last requested expansion, without storing the surrounding input (TextExpander preview/replay).
- [x] Support multiple triggers per shortcut, shared usage counts, search and duplicate detection.
- [ ] Refine word-boundary and delimiter rules and consider folder-level activation. Validate collisions across active folders and applications before enabling.
- [ ] Add per-application shortcut availability and insertion strategy controls after native tests; keep the existing exclusion list as the simple default (PhraseExpress, espanso).
- [ ] Improve library management with tags or saved filters, fast keyboard navigation and a clear conflict-resolution view for duplicate triggers; measure usability with large libraries.

### Priority B — reusable templates

- [x] Windows supports name, amount, local date and time. Chrome 1.0.3 keeps templates in sync and leaves expansion to the desktop app. Keep the browser editor focused on plain text.
- [x] Windows: insert a cursor marker from the editor and place the caret there after expansion.

- [ ] Add date/time placeholders with explicit locale, timezone and formatting, then named input fields that can reuse one answer in several places (TextExpander, Text Blaze, espanso).
- [ ] Add accessible choice lists, multiline fields, defaults, required-field validation and cancellation. Insertion must occur only after a completed form; plain-text shortcuts remain fast (Text Blaze forms, espanso forms).
- [ ] Add references to other shortcuts with bounded depth and cycle detection (TextExpander, PhraseExpress).
- [ ] Evaluate optional clipboard placeholders with a per-template warning and no logging, persistence or analytics of clipboard content (TextExpander, espanso).
- [ ] Add simple conditional sections and date arithmetic only with a documented, testable template grammar; give users a preview of the resolved output (Text Blaze formulas/conditions, PhraseExpress macros).
- [ ] Provide a safe migration preview for external formats. Preserve original IDs where possible and warn when rich formatting, forms or automation cannot be imported faithfully. Existing JSON/CSV support is not full format parity.

### Priority C — richer content and optional power features

- [ ] Measure rich-text, links, images, tables and attachments in Chrome, Word, Outlook and standard Windows fields before choosing storage and insertion formats (TextExpander, Text Blaze, aText). Keep plain text as the reliable fallback.
- [ ] Consider user-reviewed template packs and a portable library format, with explicit import and no automatic third-party code execution (espanso packages).
- [ ] Consider opt-in spelling corrections or abbreviation suggestions that operate on bounded local candidates, without general typing history or background content analysis (aText, PhraseExpress).
- [ ] Treat scripts, HTTP requests, page automation and AI content analysis as separate opt-in products requiring a security and privacy design. Never run arbitrary scripts or inspect page context during ordinary expansion (Text Blaze, PhraseExpress, espanso).

### Priority D — teams and cross-platform use

- [ ] Deliver the same personal library on Windows, the existing Chrome extension and future macOS through a versioned schema and tested migration; sync stays optional and free.
- [ ] Design Business shared libraries with owner/editor/viewer roles, invitation and revocation, per-library permissions, revision history, restore and concurrent-edit review (Text Blaze, PhraseExpress). Personal Google Drive files do not enforce team roles.
- [ ] Evaluate team templates, shared variables and administrative controls only after a trusted identity/authorization service is justified. Keep personal and team libraries separate to prevent accidental disclosure.
- [ ] Keep local-only operation and user-controlled data export as permanent alternatives to cloud features (Beeftext, PhraseExpress, aText).

Windows plan limits and trials are implemented. Payment integration remains pending. See [desktop plans](docs/MONETIZATION.md).

## Phase 3 — full public release (not ready)

- [ ] Functional Google sign-in and cross-device/extension synchronization.
- [ ] Complete compatibility/performance matrix and release security/privacy review.
- [ ] Final branding, executable icon, final privacy policy and release notes.
- [ ] Obtain real Store identity; packaged StartupTask integration; signed MSIX install/update/uninstall tests and Store certification review.
- [ ] No custom updater; use Store-managed updates. No Store submission has been performed.

## Phase 4 — future

macOS adapter, dynamic automation, shared libraries and team workspaces, optional Pro/Business entitlements and Microsoft Store purchases. All implemented features remain free in the initial release. Cross-platform purchase verification may require a centralized service; local flags cannot enforce paid licensing securely.
## Agreed future plans

Windows plan limits and trials are implemented. Payment integration remains pending. See [desktop plans](docs/MONETIZATION.md).

## Account service milestones

- [x] Local accounts API and subscription state tests with simulated Google keys and billing events.
- [x] Cloudflare preview and optional Windows profile client independent of Drive.
- [ ] Verify Google sign-in, account switching, revocation and data deletion before release.
- [x] Local monthly and yearly quotes, graduated Business rates, one-time trials and owner-managed seat transfers.
- [ ] Verify sender and live email delivery, verified purchase adapter, reconciliation and offline access before commercial release.

- [x] Windows plan comparison, explicit trial activation, seat assignment, transfer and release by BRNV ID.
- [x] Verified-email invitations, in-app acceptance, revocation and automatic notification support.

### macOS

- [x] Prepare the Worker, portable desktop entitlements, shared seat checks and owner analytics for macOS.
- [ ] Provision dedicated OAuth credentials, implement the native app, and verify Mac sign-in, Drive interoperability, team changes and insertion on hardware.

### Device sessions

- [x] List Windows and Chrome sign-ins, show last server contact and revoke one or all sessions.
- [ ] Verify on separate physical devices with real Google authentication, including offline reconnection and account switching.
