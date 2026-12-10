# Plans, accounts and cross-platform ownership

Status: architecture only. All shipped features remain available through `FreeFeatureAccess`. No purchase UI, billing, account service, cloud transport or production entitlement verifier is implemented. Basic synchronization is planned, not available yet.

Revised decision (11 December 2026): Free personal sync will initially use the user's Google Drive, with no BRNV hosting cost. Google sign-in identifies the cloud library; local features remain account-free. A trusted service for verified Pro/Business entitlements and team authorization will be designed now but deployed only when those products are ready. See [CLOUD.md](CLOUD.md).

## Agreed product model

| Plan | Intended scope |
| --- | --- |
| Free | Unlimited local shortcuts and expansion; folders, favorites, personal statistics, import/export and backups; free basic personal synchronization across Windows, Chrome and future macOS |
| Pro | Free plus advanced templates/automation and extended version history |
| Business | Pro plus shared libraries, team seats, membership roles and administration |

Prices, billing periods and numeric quotas are deliberately undecided. `PlanPolicy` describes future feature grouping; it does not restrict the current application. `ResourceAllowance` can represent cloud storage, history versions, team seats and shared libraries. There is no local-shortcut or expansion quota. Proposals require a later cost review and explicit product decision before enforcement.

## One account across platforms

Use a stable opaque BRNV account subject mapped to external authentication identities. Do not equate it with an email, Google identifier, device identifier or analytics installation ID. Windows, Chrome and macOS consume the same versioned account and library contracts through platform adapters. Google authentication proves identity; billing establishes entitlements independently; synchronization transports library changes independently.

`LibraryScope` distinguishes a personal library from a workspace library. Future storage and pending sync operations must be namespaced by account and workspace. Switching accounts cancels in-flight operations, clears cached entitlements/tokens and opens the destination namespace; it must never implicitly merge libraries. Offer an explicit reviewed copy/import flow for anonymous local data. Existing local storage has not yet been migrated to these namespaces.

Synchronization needs stable record IDs, base revisions, device IDs, tombstones, verified concurrency control and explicit conflict resolution. A timestamp-only merge is insufficient. Verify Drive file access across desktop and extension OAuth clients, plus safe simultaneous writes, before enabling live sync; see [CLOUD.md](CLOUD.md). No extension repository changes are included.

## Entitlements and corporate access

`IEntitlementService` is a future verified-claims boundary; no implementation currently claims to verify purchases. A future service must validate issuer, signature, audience, expiry and account binding before returning a snapshot. Platform purchase receipts must be verified by a trusted service and mapped to the same account. Locally editable flags are not secure license enforcement. Cross-platform purchase recognition will likely require a centralized verification service; recurring operating costs and each storefront's rules must be reviewed before implementation.

`WorkspaceAccess` models Viewer (read), Editor (read/edit), Admin (membership management) and Owner (billing management). Client checks support UX only: the future service must enforce membership and resource ownership on every request. Administrative operations need additional rules for invitations, ownership transfer and preventing removal of the final owner; these flows are not implemented. Audit records should describe administrative actions without capturing shortcut text, keyboard input or clipboard contents.

## Downgrades, offline use and data preservation

Expiration or loss of connectivity must not disable local typing expansion, reading or export. Downgrades retain existing local data and free basic synchronization. Paid-resource overages should prevent new paid-resource creation, with a clear recovery path, rather than silently deleting libraries or history. Decide a documented offline grace period for previously verified paid capabilities before launch; never treat an unsigned local flag as proof of purchase.

Before enabling monetization: implement real authentication and account isolation, verify cross-platform synchronization, deploy entitlement verification and server authorization, test offline expiry/downgrades/account switching, agree quotas/prices, review store policies, and only then add purchase UI. The current unit tests cover free feature guarantees, quota boundaries/overflow and account/workspace role separation; they do not establish production authorization security.
