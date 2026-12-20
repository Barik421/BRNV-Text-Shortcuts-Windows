# Plans, accounts and cross-platform ownership

## Desktop access

| Plan | Windows library |
| --- | --- |
| Free | 30 enabled plain shortcuts, five writable folders, unlimited expansions, basic statistics, personal sync, search, import, export and backups |
| Pro | Unlimited personal shortcuts and folders, rich formatting, dynamic fields, aliases and activity charts |
| Business | Pro for assigned seats plus team folders with server-side permissions. Owners can manage seats without assigning themselves one. |

Profile lets a Free user swap active entries and writable folders. Local preferences contain IDs only. Eligible shortcuts fill vacant slots by creation date then ID. Folder selection defaults to stable ID order. Existing folders remain readable. A shortcut in an extra folder can still be active. Import, restore and Drive sync retain the whole library. Returning to Pro reactivates all previously enabled shortcuts. The plan never rewrites enable flags or template data.

The authenticated Worker profile returns desktop access and the catalog. A Pro trial lasts 14 days. Business trials have five seats for 30 days. Only expired paid personal Pro terms have three extra days of desktop access. Revocation does not grant grace. No payment processing is connected.

Windows caches the last server grant with current-user DPAPI tied to the encrypted account session. Offline personal capabilities expire after seven days or at the grant deadline, whichever comes first. The client periodically checks expiry and refreshes the profile on account token renewal. Offline access cannot detect revocation until reconnection or expiry. Local enforcement is not tamper-proof. Team authorization remains online. Personal usage and library contents are not sent to the Worker for counting. Chrome is outside this desktop policy.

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
