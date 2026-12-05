# Display and DPI checks

Run on Windows from the repository root:

```
dotnet run --project tests/Brnv.LayoutChecks -c Release
```

The harness instantiates the real WPF window with a synthetic SQLite database and suppresses production startup. It does not initialize keyboard hooks, tray integration, account services or the user's profile. Its exact temporary database files are removed after the run. Synthetic screenshots are saved to ignored `artifacts/layout-checks` and CI artifacts; never use real shortcut data in these checks.

The matrix covers 11 languages, 900x500 and 1200x820 logical window sizes, and library, statistics, settings and editor pages (88 cases). It asserts that essential headers/save actions stay inside the window, the short editor can scroll and statistics adapt their columns. Ukrainian/light-theme pages are rendered at 120, 144 and 192 DPI (24 images). These checks cannot prove every label is readable; inspect screenshots for clipping. They also do not emulate Windows display-scale changes or WM_DPICHANGED. Other themes, import previews, folder forms and full keyboard interactions remain manual coverage.

The production manifest explicitly requests PerMonitorV2, falling back to PerMonitor. WPF owns startup; WinForms is used for NotifyIcon only. WFO0003 is suppressed only in Desktop because its recommendation assumes a WinForms ApplicationConfiguration startup path that this WPF application does not use. NuGet vulnerability warnings remain enabled. References: [Microsoft DPI manifest guidance](https://learn.microsoft.com/en-gb/windows/win32/hidpi/setting-the-default-dpi-awareness-for-a-process), [WFO0003](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/compiler-messages/wfo0003).

Manual release gates (not established by render tests):

- [ ] Launch at Windows display scales 100%, 125%, 150% and 200%; confirm text, title bar, icons and native dialogs remain sharp and usable.
- [ ] Move a running window between monitors with different DPI in both directions. Check normal/maximized state, tray menus, dropdown placement and editor focus.
- [ ] Verify maximize/restore and taskbar working-area changes. Current minimum supported working area is 900x500 logical pixels; smaller working areas remain unsupported.
- [ ] Test dark/system themes, long translated text, import preview, folder forms and keyboard navigation at each scale.
- [ ] Confirm startup window fits the primary working area, including a 1920x1080 display at 200% when its working area meets the minimum. Startup sizing does not persist monitor placement.

Do not mark physical-monitor tests complete based on rasterized screenshots.
