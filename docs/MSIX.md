# MSIX and Store preparation

The current build is an unpackaged desktop executable. `packaging/AppxManifest.xml.template` and placeholder PNG assets are staging inputs, not a certified or signed package. There is no invented publisher identity, certificate or Store credential.

After obtaining the real package name, publisher distinguished name and display name from the authorized Store account:

```powershell
dotnet publish src/Brnv.Desktop -c Release -r win-x64 --self-contained true -o artifacts/win-x64
./packaging/Prepare-Package.ps1 -PackageName $realPackageName -Publisher $realPublisher -PublisherDisplayName $realDisplayName
MakeAppx.exe pack /d artifacts/win-x64 /p artifacts/BRNV.msix
```

Use the Windows SDK MakeAppx/SignTool and an authorized signing identity for sideload testing. Do not commit keys or passwords. The preparation script does not sign, install or submit anything. The initial template targets Windows Desktop build 19041 and x64. Replace placeholder logos, add scale variants and final executable/tray branding before public release.

The required restricted capability is `runFullTrust` for the desktop process. There is no administrator manifest request or `uiAccess` bypass. Full trust does not mean elevated privileges. Keyboard/mouse hooks, UI Automation checks and SendInput run only in the logged-in interactive session. Closing the main window keeps that process alive in the tray; it is not a service, Windows background task or arbitrary boot-time agent.

**Packaged startup remains a release blocker.** The current Settings startup toggle uses HKCU Run for unpackaged builds. Before distributing MSIX, replace that path for packaged execution with a declared desktop StartupTask and supported user-controlled enable/disable API. Do not assume Run-key behavior works inside MSIX. Respect startup disablement in Windows Settings/Task Manager. No startup extension is enabled in the current template.

Test standard install/uninstall, user data location/retention, Store-managed updates, tray restart after update, high DPI and package identity. No custom updater should be added. Store review must explicitly explain global hook purpose, transient detection state, exclusions, password-detection limits and background/tray behavior. Certification acceptance has not been established.

References: [manual desktop package components](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-manual-conversion), [desktop integration/startup extensions](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/desktop-to-uwp-extensions), [StartupTask](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.startuptask).
