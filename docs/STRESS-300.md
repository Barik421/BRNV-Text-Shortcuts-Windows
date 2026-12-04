# 300-shortcut stress verification

Run the repeatable synthetic test with:

```powershell
dotnet test BRNV.TextShortcuts.sln -c Release --filter FullyQualifiedName~ThreeHundredShortcutsFullLifecycleStress --logger "console;verbosity=detailed"
```

The test creates 300 shortcuts in six folders in a disposable on-disk SQLite database. It includes 100 favorites, 30 disabled shortcuts, Unicode/emoji, quoted text, tabs and CRLF, and 30 large entries with 10,000 consecutive spaces and 1,000 repeated multilingual lines. The user's live library is never touched.

Observed on the development Windows machine on 2026-12-04 (one run, not a performance guarantee):

| Check | Result |
| --- | --- |
| 300 individual SQLite saves | 4,030 ms |
| ViewModel load plus 300 full-content searches | 8,923 ms total |
| 30,000 trigger attempts, 27,000 enabled | 50 ms |
| JSON/CSV export, import and repeat imports | 291 ms |
| 30 edits, 30 deletions and restoring all 300 | 691 ms |

Assertions verify exact persisted text after reopening, exact JSON/CSV text and flags, stable shortcut IDs, no duplicates after repeated import, all folders, search hits, favorite/disabled/folder filters, bounded card previews, disabled-trigger rejection and normalized newline insertion batches. Restore recovers all 300 original texts after mutations.

No data loss or correctness failure was observed. This test exercises the real repository, ViewModel and core matcher; it does not render 300 WPF cards, measure idle CPU/RAM, or verify physical insertion through native Windows hooks into external applications. Those remain separate native compatibility/performance checks.
