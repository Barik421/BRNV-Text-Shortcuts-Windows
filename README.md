# BRNV Text Shortcuts for Windows

A free, offline-first Windows text expansion application. Create `;hello`, give it a replacement, and type the trigger at the start of a field or after whitespace. Free works offline without an account and supports 40 active plain shortcuts, five writable folders and unlimited expansions. See [plan rules](docs/MONETIZATION.md).

## Current implementation

### Shared team folders on Windows

Sign into the BRNV profile. A Business owner can create folders under **Profile → Team folders** and assign each accepted member **No access**, **Use only** or **Can edit**. Members can use active triggers and quick search. Editors can also create, update and remove shared shortcuts. Only the owner can delete a folder or grant access. Deletion is immediate and does not go through personal Trash.

Use the formatting toolbar, **Add field** and preview in the shared editor. Name, amount, date, time, custom fields, dropdowns and cursor placement work like personal shortcuts. Shared templates cannot request clipboard contents. All recipients need an updated Windows client to see rich shortcuts. Older clients receive only plain entries. The destination app determines which styles survive paste.

The Windows app checks for team updates every 30 seconds in the background. A conflicting personal trigger takes priority. Shared data is held in memory separately from personal SQLite, statistics, backup and Google Drive. Team access requires connectivity. The Chrome extension does not participate.

Select text in the Windows replacement editor and use Ctrl+B, Ctrl+I, Ctrl+U, highlighting or paragraph alignment. Clear formatting returns the selection to plain text. Ctrl+V in the Windows editor reads supported HTML and RTF styles from the clipboard. Bold, italic, underline, paragraph alignment and a single highlight color are supported. The Unicode text controls spacing and line breaks. Unsupported content, mismatched text or excessively large markup falls back to plain text. Fonts, exact colors, images and table layouts are outside this subset. Windows stores style ranges in SQLite and native BRNV JSON/CSV. Drive and Chrome carry plain content only. A changed incoming body drops stale local formatting. Templates with a clipboard field expand as plain text to avoid overwriting the source clipboard.

Formatted expansion temporarily places Unicode, HTML and RTF on the clipboard, then requests paste. The destination decides which styles to keep. Clipboard restoration is best effort. For large plain text, enable clipboard paste in Settings to send the answer in one block. Test multiline snippets in a draft first, especially in chat apps that send on Enter.

Drag a shortcut card onto a folder in the temporary sidebar to move it. Drag a checked card to move the checked group. Drop on None to remove folder assignment or press Escape to cancel. Pin a card to keep it above unpinned entries within the current filter and sort order. Pins are local to Windows. Quick search prioritizes exact triggers before pins.

In the Windows editor, use **Add field** for text inputs and dropdowns. Text inputs accept default values. Each choice can insert its label or a separate multiline reply. Required lists start on the first option. Reopen the menu to reuse or edit a field. Repeated fields are asked once. Preview uses the default or field name and the first choice. Definitions are stored with shortcut text, so exports and synced copies include all choices and defaults. Never store secrets in defaults. Chrome does not render these custom fields and may insert their raw definitions. Use Windows for these templates.

Windows Trash offers 30 days to restore deleted shortcuts and folders. Deleting a folder keeps shortcuts active. Restoring it reattaches unassigned members and leaves moved shortcuts in their new folders. Restore deleted shortcuts separately. Resolve name or trigger conflicts before retrying. Trash is local. Restored library records participate in normal sync. Database schema 2 requires updated Windows and DriveProbe binaries. Version 1 backups remain readable.

Use **+** beside the first trigger to add another spelling such as `;hi` for `;hello`. **×** removes an extra trigger. **?** shows an example. All triggers share the same replacement and usage count. Update both the Windows app and the Chrome extension before syncing additional triggers.

- C# / .NET 10 LTS, WPF, MVVM library state, SQLite local persistence.
- Create, edit, duplicate, delete, enable, favorite, categorize and search shortcuts; name, use-count and modification sorting; status and folder filters; single-click in-window editing.
- Dedicated folder navigation; create a folder and select existing shortcuts, bulk-add to a folder, or move a shortcut directly from its card.
- Immediate or delimiter-based global expansion, Unicode SendInput and optional clipboard insertion, pause hotkey, process exclusions, focus/mouse resets and password checks.
- Tray menu, close/minimize to tray, single instance, optional unpackaged Windows startup.
- Light, dark and system themes in Settings (System by default). English, Ukrainian, German, Polish, Spanish, French, Portuguese, Italian, Japanese, Korean and Simplified Chinese, with system-language selection and English fallback.
- Local daily/device counters, time estimates, daily/weekly/monthly charts and statistics reset.
- Versioned BRNV JSON and CSV import/export, reviewed external imports, SQLite backups and validated restore with a recovery backup.
- Optional daily activity reporting after successful expansion, independent of sign-in; optional accounts and desktop plan checks without checkout.

Optional Google Drive sync works in paired local Windows and Chrome test builds. A live automatic round trip passed. For setup, sync timing and known limitations see [personal Drive sync](docs/CLOUD.md). Public distribution and billing remain future work. The owner dashboard separates opt-in installations from account registrations.

## Build and run

Use a supported Windows 10/11 x64 system (Windows 10 2004 / build 19041 or newer is the intended package baseline) and the latest servicing release of the **.NET 10 SDK**. Windows 11 is the preferred development environment. The SDK includes the WPF desktop targeting pack. No administrator access is required by the app.

```powershell
dotnet restore BRNV.TextShortcuts.sln
dotnet build BRNV.TextShortcuts.sln -c Release
dotnet test BRNV.TextShortcuts.sln -c Release --no-build
dotnet run --project src/Brnv.Desktop -c Release
```

Create an unpackaged build with its runtime included:

```powershell
dotnet publish src/Brnv.Desktop -c Release -r win-x64 --self-contained true -o artifacts/win-x64
```

Run `artifacts/win-x64/Brnv.Desktop.exe`. Keep the published directory in a stable location if enabling startup. Exit from the tray before replacing binaries. Windows builds and tests are configured in `.github/workflows/windows.yml`; the workflow has read-only repository permission and uploads only published application binaries.

## Project structure

```text
src/Brnv.Core       Models, validation, prefix-tree matching, statistics, service contracts
src/Brnv.Storage    SQLite repository, schema initialization, import/export, backup/restore
src/Brnv.Desktop    WPF views/view model, localization, design tokens, Windows hook/tray/startup
tests/Brnv.Tests    Portable core and SQLite tests
packaging          MSIX manifest template, staging script, placeholder branding assets
docs               Compatibility checklist, packaging and cloud design notes
```

The core and storage projects have no WPF dependency. The desktop composition root creates services explicitly. UI rendering and file dialogs stay in the view; library state and validation coordination are in the view model. Native hook implementation is isolated in `WindowsExpansionEngine`.

## Data and privacy

Data lives in `%LOCALAPPDATA%\BRNV\TextShortcuts\library.db`. Save applies editor changes transactionally. Cancel discards the editor copy. The database, exports and backups are **not encrypted**. Do not put credentials in shortcuts. Personal statistics remain available offline and do not depend on analytics consent.

There is no network transport in this release. The matcher retains only a prefix-tree position for a possible trigger, not a typing history. Ordinary typed text, window titles, clipboard data and passwords are never logged or transmitted. Clipboard insertion briefly replaces the clipboard, then attempts restoration only if another application has not changed it. See [PRIVACY.md](PRIVACY.md).

## Important limitations

- Test global expansion in each application before relying on it. No broad compatibility claim is made for Chrome, Edge, Firefox, Word, Outlook, Notepad, Telegram, Slack or Discord yet.
- Elevated apps, secure desktop, games, remote desktops, custom editors, IMEs/dead-key composition and unusual keyboard layouts may not work. The app does not elevate or bypass UIPI.
- A successful SendInput count means Windows accepted input events; it does not prove that the target inserted the intended text. Partial insertion is not rolled back automatically.
- Password detection relies on UI Automation. Unavailable automation fails closed; custom sensitive fields that do not identify themselves as passwords cannot be reliably detected. Exclude sensitive applications using process names without `.exe`.
- Triggers are case-sensitive, 2–64 UTF-16 code units, without whitespace/control characters. Normal matching starts after whitespace or an input-context reset. Immediate-mode prefix overlaps are rejected; delimiter mode supports them. Mid-word expansion is intentionally restricted. Emoji in replacements is supported; complex grapheme triggers can erase differently in individual applications.
- Tab/Enter delimiters may move focus or submit a form before replacement; use space for those targets. Rapid typing during the safety check cancels expansion instead of risking deletion of newer text.
- The clipboard path can affect clipboard history or clipboard managers. Restoration is best effort, particularly for delayed/rich formats or slow target applications. Unicode insertion is the default.
- Search/filter/sort use an in-memory library snapshot; card previews are bounded. Database reload and import operations currently run on the UI thread. Very large libraries/imports may cause pauses; profile before public release. Folder rename and delete are implemented; deleting a folder preserves its shortcuts without a folder. The interface uses flat folders; legacy parent metadata remains preserved for compatibility. New translations need native-speaker review before public release.
- Settings changes apply on Save, except withdrawing analytics consent, which takes effect immediately. The pause hotkey supports Ctrl+Alt+F1–F12.
- Corrupt databases are preserved instead of silently overwritten. Preserve the data directory and recover from a known-good backup. No automatic repair of damaged SQLite pages is claimed.

## Next steps

Version 0.3.2 centralizes folder/format selection in Settings and marks favorites with a filled button star. See [supported formats](docs/IMPORT-EXPORT.md) and [release preparation](docs/RELEASE.md). `./packaging/Build-Portable.ps1` produces a tested portable ZIP and SHA-256 checksum; the application is still an unsigned preview.

Complete the [Windows manual checklist](docs/WINDOWS-TESTING.md), profile large libraries, harden insertion under real keyboard layouts, then complete the remaining sync release checks in [CLOUD.md](docs/CLOUD.md). Prepare signed MSIX and Store startup integration only after compatibility testing; see [packaging notes](docs/MSIX.md). No credentials are needed to build or run locally.

Technical references: [.NET LTS policy](https://dotnet.microsoft.com/en-us/platform/support/policy), [SendInput restrictions](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput), [keyboard hook lifetime](https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelkeyboardproc).

## Automatic local backups

Automatic backups are enabled by default; an existing saved opt-out is preserved. Use Settings to change this preference and save. While BRNV is running, a background check at startup, after saving settings and once per hour creates a copy if the last one is at least 24 hours old. The latest two automatic copies are retained: the latest and previous daily copy. The Open backup folder button opens the local backups directory in File Explorer. The Settings page shows the last successful copy and offers direct restore of the latest copy; restoration requires confirmation and an application restart. Copies live beside the database in the backups subfolder and are not encrypted. Disabling retains existing copies; an active job finishes. Manual and recovery copies are never pruned by this policy. No scheduled task or background Windows service runs when BRNV is closed.

Version 0.2.0 adds optional shortcut numbering in Settings (off by default). Numbers follow the currently visible list and never change saved names. The About version is read from the assembly; release versions are set in Directory.Build.props and mirrored in the MSIX template.

### Quick shortcut search on Windows

With expansion enabled, focus a text field and press **Ctrl+Alt+Space**. Search by name, trigger or replacement, select with the arrow keys and press Enter to insert. Escape dismisses the picker. Insertion requires Windows to identify the original focused control. Another application can reserve the hotkey.

### Moving a library to BRNV

In Settings, select the destination folder or keep All shortcuts, then choose Import. The format selector only controls export. Review unchecked rows before confirming. Repair missing triggers or text and check Include, or leave these entries out. Duplicate triggers and conflicts with existing records can still block the transaction.

Supported inputs include BRNV archives, Text Blaze v7 folder JSON, comma-separated CSV (including TextExpander abbreviation/snippet/label and shortcut/contents columns), Raycast snippet JSON arrays, Alfred .alfredsnippets ZIP collections containing plain alfredsnippet JSON, and Apple XML text replacement plists. Alfred collection-wide prefixes and suffixes are not applied. Check the triggers in preview. Binary plists and proprietary .textexpander files are unsupported. Rich formatting may be lost and automation commands remain literal. Files are limited to 20 MB.

### Dynamic shortcuts

Use the buttons below the replacement text to insert a name, amount, date or time at the caret. For example, type “Hello ”, click Name, then add “, your bonus is ”, click Amount and type “ EUR.” Each distinct question appears once per expansion. Enter confirms and Escape cancels. Date and time use the local device clock (DD.MM.YYYY and 24-hour HH:mm).

Windows and Chrome store the same literal markers ⟦name⟧, ⟦amount⟧, ⟦date⟧ and ⟦time⟧. Only the original template belongs to the library. Answers are applied once at insertion. Legacy brace syntax stays literal. Use extension 1.0.4 or later. Chrome stores and syncs these templates but leaves their triggers for Windows. Without the desktop app the trigger remains in the field.

### Cursor placement

Place the caret in the replacement text and choose Insert cursor. Press the button at a different location to move the single ⟦cursor⟧ marker. Windows removes the marker and moves back from the end of the expanded text, counting visible characters including any delimiter. Chrome extension 1.0.4 leaves this expansion to Windows. Editors that intercept arrow keys, reformat text or handle bidirectional text differently can place the caret elsewhere.

## Accounts API

See [backend setup and contract](backend/README.md) for the deployed Cloudflare preview. The Windows test launcher provides the installed Google OAuth configuration. Under Profile → Subscription, sign in explicitly to register or retrieve a BRNV account. Drive and local access are independent.

Signed-in users can compare monthly and annual estimates, start a one-time trial after confirmation, and invite employees by Google email and manage Business seats. The Business quote is the graduated total for the selected number of seats. A Business trial always starts with five seats. No card, checkout, automatic renewal or editor restrictions are enabled.

Under Profile, a Business owner can reserve a seat with an employee’s Google account email. Select Invite to create an in-app invitation and submit the notification automatically when a sender is configured. The roster distinguishes provider acceptance from unconfirmed or failed attempts. The employee signs in to BRNV with that same address, refreshes Profile and accepts or declines. Existing openid-only sessions need to sign in again to verify email. Transfers keep the previous seat holder until acceptance.
