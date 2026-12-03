# Local application review — 2026-12-03

## 1. Folders

Implemented rename and confirmed deletion in the folder list. Deletion retains every shortcut (including existing tombstones), usage, IDs and replacement content; affected shortcuts become unfiled. Legacy child folders become roots. Writes are transactional. Rename rejects blank, overlong and duplicate names. Automated tests cover these invariants and duplicate rejection. Observed the rename page and Cancel in Windows without changing the user's records.

## 2. Long text, whitespace and emoji

Four synthetic fixtures passed exact SQLite save/read, JSON export/import and database backup/restore roundtrips:

- 10,000 consecutive spaces with leading/trailing spaces.
- Tabs, repeated empty lines, CRLF, LF and lone CR.
- Skin tones, family ZWJ emoji, Ukrainian flag, variation selectors, combining accents and CJK text.
- 20,000 repetitions of a multilingual line (340,000 UTF-16 code units).

The production Unicode insertion encoder is covered by the same fixtures. It emits bounded batches of at most 128 UTF-16 units without separating surrogate pairs, preserves spacing and converts CRLF/lone CR/LF to Return events. The Windows adapter yields between batches and rechecks focus, user input, pause and disposal before continuing. Failure is reported without counting success; partially inserted text is not rolled back.

These are encoding/data tests, **not proof of physical-keyboard delivery in another application**. The user reports ordinary expansion works; target application/version/layout details were not supplied. Injected automation input is intentionally ignored by the hook. Native delivery of long text/emoji, clipboard preservation and typing during insertion remain unchecked. Editors may auto-indent or interpret Return as Send; clipboard insertion is an optional alternative, with the documented clipboard-history/restoration limitations. Complex emoji triggers still have target-dependent deletion semantics.

## 3. Backups and recovery

Manual backup/restore roundtrips, malformed-file rejection, identity preservation and consent withdrawal pass. Restore now rejects invalid/cyclic folder hierarchies. Every repository restore first creates a unique recovery copy after source validation; backup failure prevents replacement. Earlier recovery copies are not overwritten. Tests confirm the recovery copy contains the pre-restore data.

Scheduled backups, retention controls and guided startup recovery remain **not implemented**. Recovery copies are local, unencrypted, contain shortcut content and are not automatically pruned. No corruption repair is claimed.

## 4. Performance and lifecycle

Removed quadratic trigger lookup from import by using dictionaries/sets. Search, sorting and filters no longer reread SQLite per keystroke. Replacing the result collection sends one notification instead of thousands. Cards display a bounded 240-unit preview; search and editor still use the full text.

One Release run on this workstation, synthetic records only:

| Operation | Measured time |
| --- | ---: |
| Import 10,000 shortcuts | 367 ms |
| Load view model with 10,000 shortcuts | 137 ms |
| Cached search over 10,000 shortcuts | 39 ms |
| Configure matcher with 10,000 shortcuts | 6 ms |
| Match 10,000 synthetic triggers | 30 ms |

These are single-run diagnostic measurements, not cross-device budgets or native-hook timing. Database reload/import still run synchronously on the UI thread; very large input may pause the UI. Startup, idle memory/CPU, physical hook latency, Windows sign-in, and a long background soak remain unmeasured. Observed graceful Exit through the quick menu and launching the updated build. No startup registration or privacy preference was changed during review.

## 5. Interface and localization

Observed in the current Windows dark-theme session: Save Settings is the last control below backup actions and About; folder action buttons, rename form and Cancel are usable. The incorrect shortcut subtitle on folder rename was removed after inspection. Automated locale key parity covers all eleven languages, including the folder-deletion confirmation.

Full light/dark coverage, 125/150/200% DPI, screen readers, high contrast, every language's text fitting and native-speaker review remain unchecked. No blanket accessibility or Windows 10/11 compatibility claim is made.

## Verification

Release solution build: zero warnings/errors. 46 automated tests passed. Self-contained Windows publish passed. Test fixtures use temporary synthetic databases, never the user's library. See WINDOWS-TESTING.md for the remaining native matrix.
