# Development rules

- Product terminology in Ukrainian is “шорткат”, not “скорочення”.
- Use “Папки” / “Folders” in the interface; preserve existing Category schema names for data compatibility.
- Match the BRNV extension's red-accent visual identity. Keep both themes readable, including menus, dropdowns and editor fields.
- Google sign-in, cloud synchronization and Microsoft Store publication are last-stage work; prioritize local UX and reliability.

- Build a free, offline-first, privacy-first application without advertisements, limits, mandatory accounts or paid infrastructure.
- Preserve existing data and valid files. Do not silently overwrite corrupted databases, conflicting imports or future schemas.
- Use .NET 10 LTS and keep native/WPF dependencies in Desktop. Core and Storage remain portable and testable.
- Keep architecture practical for one maintainer. Prefer explicit service composition over unnecessary frameworks.
- Never log keyboard input, clipboard contents, shortcut content, credentials, window titles, full exceptions or sensitive paths. Do not add analytics transport without explicit scope, valid configuration, consent gating, sanitization and withdrawal tests.
- No disk/network/UI Automation work inside keyboard hooks. Bound candidate state, ignore injected events, cancel stale targets, honor exclusions and do not bypass Windows security or request elevation.
- Keep user-facing text in both locale resources. Centralize colors/styles. Do not add fake cloud/login/purchase controls.
- Use transactions and schema migrations for storage changes. Back up before destructive restore and test malformed input, conflict rejection and identity preservation.
- Run `dotnet build BRNV.TextShortcuts.sln -c Release` and `dotnet test BRNV.TextShortcuts.sln -c Release`. Add meaningful tests for changed logic. Keep NuGet audit warnings enabled; do not suppress vulnerabilities to pass builds.
- Native behavior requires actual Windows testing. Record only observed results and leave unexecuted checklist items unchecked.
- Never edit the browser extension repository or deploy/submit a Store package without separate authorization.
- Verify shared Google OAuth app-data access before implementing Drive sync. Do not claim timestamp-only merge is safe.
- Keep authentication, sync, analytics, personal statistics and licensing independent. All implemented features remain available through the free access provider.
- No production credentials, real user data, certificates, private keys or SDK downloads in source control. `.tools`, `artifacts`, databases, bin and obj stay ignored.
- Prioritize correctness of insertion, data integrity and cleanup over animations. Document unfinished release work honestly.
