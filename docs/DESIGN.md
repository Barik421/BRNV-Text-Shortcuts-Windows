# BRNV desktop design

The desktop follows the owner's browser extension: [dashboard styles](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/dashboard.css), [settings styles](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/settings.css), and [rounded icon](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/icons/icon.svg). Reference revision: 6801b4200e0da45073dd18bbd601c5ef9c7fec3c. No extension files were modified.

Light surfaces use #F4F4F6 / white, dark surfaces #13171D / #1E242D. Accent is #D93036 in light mode and #F04B4F in dark mode. Theme.xaml owns all control templates and semantic brushes; App applies the same palette at runtime.

The library uses rounded shortcut cards, a visible search hint, inline icon actions with localized tooltips, and an empty state. Sidebar selection has a soft accent background. Theme selection is only in Settings: Light, Dark or System (the default). Settings are grouped into appearance, Windows behavior, expansion, privacy and backup cards. Switches, menus, dropdowns, inputs and scrollbars follow the selected theme.

The Ukrainian term is “шорткат”. Account navigation is hidden until a real account feature is prioritized. Pause remains available in the tray, via hotkey and through the expansion setting.

The Recently Used navigation entry is hidden following the owner's UX feedback. Clicking a shortcut card (or pressing Enter on a focused card) opens the editor as a page inside the main window. Inline action buttons remain independent. New, Edit and Duplicate share this page, with a fixed Save/Cancel footer and scrollable form. Cancel discards the copied draft; navigating elsewhere prompts when it has changed. Returning preserves the originating section, search and folder filter.

Folders is the user-facing name for the existing Category model; no data migration is needed. The compact editor keeps Save and Cancel outside its scrolling form, uses 40px single-line fields and a 120px multiline area. Buttons have 2px outlines. Short page, hover and chart transitions respect Windows client-area animation and high-contrast preferences.

Statistics uses six summary cards, daily bars for 7/30 days, Monday-based weekly bars for eight weeks, and calendar-month bars for twelve months. Empty periods remain zero; no sample activity is inserted into the user's database. Pure Core aggregation fills gaps, sums device counters and excludes future dates. Counts report engine insertion events; savings remain estimates.

The notification menu retains native Windows dismissal behavior with a custom renderer, larger targets, icons and the shared semantic palette. It and the WPF header menu use the same action definitions and state-dependent pause/resume labels. The Chrome button opens the verified [BRNV Chrome Web Store listing](https://chromewebstore.google.com/detail/brnv-text-shortcuts/gknleebgchfajpjiijjmbbikfpdabmon) through the default browser; it does not install an extension or enable synchronization.

The app icon uses the extension's rounded document/arrow motif. Generate-Assets.ps1 renders transparent-corner PNG assets and a multi-resolution ICO (16–256 px). The matching SVG is retained as a vector source.

Interface icons now use the shared `Icon` vector catalog: a 24-unit canvas, 1.8-unit rounded strokes and explicit semantic names. WPF draws these paths directly; the native tray menu receives transparent 64px renders of the same paths, scaled into its image slots. This removes symbol-font dependencies, incorrect glyph meanings and text-baseline offsets. Icon-only actions keep their localized accessible names. The main library and header menu were visually checked after the replacement; notification-area rendering across DPI settings still needs manual verification.

Folders open as a dedicated library state with their own title and selected Folders navigation. Save/Cancel returns to that folder. Create folder opens the name field and a searchable multi-selection list; existing folders offer Add existing shortcuts. Card folder buttons move a single shortcut. Each batch is transactional and preserves usage. The parent-folder control is removed; legacy metadata remains intact. Eleven complete locale resources are shipped, with autonyms in Settings and regional/system fallback. Russian is not offered. Translations require native-speaker editorial review before public release.
