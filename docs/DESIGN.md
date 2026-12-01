# BRNV desktop design

The desktop follows the owner's browser extension: [dashboard styles](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/dashboard.css), [settings styles](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/settings.css), and [rounded icon](https://github.com/Barik421/BRNV_Text_Shortcuts/blob/main/icons/icon.svg). Reference revision: 6801b4200e0da45073dd18bbd601c5ef9c7fec3c. No extension files were modified.

Light surfaces use #F4F4F6 / white, dark surfaces #13171D / #1E242D. Accent is #D93036 in light mode and #F04B4F in dark mode. Theme.xaml owns all control templates and semantic brushes; App applies the same palette at runtime.

The library uses rounded shortcut cards, a visible search hint, inline icon actions with localized tooltips, and an empty state. Sidebar selection has a soft accent background. The header theme menu offers Light, Dark and System and saves immediately without altering startup or hotkey registration. Settings are grouped into appearance, Windows behavior, expansion, privacy and backup cards. Switches, menus, dropdowns, inputs and scrollbars follow the selected theme.

The Ukrainian term is “шорткат”. Account navigation is hidden until a real account feature is prioritized. Pause remains available in the tray, via hotkey and through the expansion setting.

The app icon uses the extension's rounded document/arrow motif. Generate-Assets.ps1 renders transparent-corner PNG assets and a multi-resolution ICO (16–256 px). The matching SVG is retained as a vector source.
