# BRNV accounts and subscriptions

The Windows profile uses the Cloudflare preview at https://brnv-accounts.brnv-accounts.workers.dev. The live D1 database is separate from local development. No checkout or payment adapter is enabled. The initial desktop build stays free. Google Drive sync runs independently. A BRNV account does not require granting this API access to Drive.

## Run locally

The Windows team editor sends X-BRNV-Shared-Version: 2 on both GET and POST /v1/shared. A v2 save includes a formatting array, even if empty. Offsets are UTF-16 units in the displayed template after removing packed field definitions. Only numeric style flags and alignment are accepted, with at most 4096 spans. The server rejects the clipboard placeholder. The existing JSON column stores enriched items with version 2. Legacy reads omit enriched items and legacy item mutations targeting them fail. Deploy the Worker before distributing new clients.

For team folders apply migration 0005_shared.sql. GET /v1/shared returns the authenticated actor's authorized folders. POST /v1/shared takes accountId and action (create, grant, save, remove, deleteFolder). Except for create, include folder and its expected revision. A stale revision or insufficient access returns 409. Never automatically replay a write after a timeout. Read the folder again. Folder contents are plain text, up to 32,000 UTF-16 units per replacement, 1 MB serialized per folder. Windows bounds the full response at 16 MiB. Add pagination before large rollouts. The service rechecks active terms and seat capacity at write time. Removing or transferring seats revokes grants. Expiration suspends access without deleting data.

Use Node.js 24 and npm from this directory.

```sh
npm ci --ignore-scripts
npm run migrate:local
npm test
npm run dev
```

Tests bundle the Worker in dry-run mode and use an isolated Miniflare database, ephemeral signing keys and a simulated Google public key endpoint. No cloud account is required. The dev database stays under .wrangler. Check GET http://127.0.0.1:8787/health for liveness. The account routes return 503 until you set GOOGLE_CLIENT_IDS in an ignored .dev.vars file to a comma-separated allowlist of public Google OAuth client IDs for supported BRNV apps. Keep local bindings on loopback. Never send real tokens over plaintext HTTP.

## Client contract

Send a fresh [Google ID token](https://developers.google.com/identity/openid-connect/openid-connect) as `Authorization: Bearer <id_token>` over HTTPS. The following account routes accept no body or query parameters. Never send a Drive access token, refresh token, OAuth client secret or shortcut data. The Worker verifies the signature with Google's public keys, issuer, audience, presenter if present, subject and lifetime. Use a distinct user action for creating a BRNV account.

- POST /v1/account creates or retrieves the account. The same Google subject maps to one BRNV UUID across approved clients.
- GET /v1/me retrieves the account without registering it. A missing account returns 404.
- Both return 200 with the following shape. Invalid credentials return 401. Treat 503 as temporary unavailability and keep local editing and Drive independent.

```json
{"accountId":"<uuid>","createdAt":"2026-01-01T00:00:00.000Z","subscription":{"plan":"Free","status":"free","validUntil":null}}
```

## Subscription authority

Only a future trusted billing Worker should receive a private [service binding](https://developers.cloudflare.com/workers/runtime-apis/bindings/service-bindings/rpc/) to VerifiedBilling.applySnapshot. Never expose it to HTTP clients. The adapter must verify the purchase with its provider, bind the purchase to the authenticated BRNV account and map trusted product IDs to plans. Each call supplies a complete snapshot:

- provider, eventId, subscriptionId and accountId are opaque identifiers. Use no emails, receipts or payment details.
- revision is a strictly increasing positive integer per provider subscription. If events lack reliable ordering, reconcile against provider state with serialized updates before assigning revisions. Never order by delivery time.
- plan is Pro or Business. status is active, canceled or revoked. validUntil is a UTC Unix timestamp in milliseconds.

Identical retries return duplicate. Conflicting revisions, changed event IDs' payloads and ownership changes fail. Earlier revisions can be stored but cannot supersede later ones. Cancellation keeps access until expiry. Revocation ends it immediately. Business takes precedence over Pro among valid subscriptions. No valid subscription yields Free. New snapshots require period (monthly or yearly) and seats (1 for Pro, at least 5 for Business). Business accountId identifies the owner. Legacy Business snapshots without capacity require verified reconciliation to grant seats.

## Before launch

For this preview the ignored wrangler.live.local.jsonc file selects the remote D1 ID, workers.dev and the desktop Google client ID. Keep wrangler.jsonc local. Use the private config explicitly for remote migrations and deployments. Before general release separate production from staging. Require HTTPS, request limits and redacted infrastructure logs. Check deletion, retention, recovery, identity switching and real Google sign-in. Windows uses browser sign-in with openid, email, profile and PKCE. Windows reads GET /v1/profile for personal access, remaining trial eligibility, price tiers and the owner roster. Confirming a trial or seat change sends one mutation followed by a fresh read. Reopen Profile to reconcile an interrupted request. The free desktop provider remains active. Verify provider events and offline access policy before enforcing paid features. Do not grant paid access from local flags or synced files.

Track [Worker request and CPU limits](https://developers.cloudflare.com/workers/platform/pricing/) and [D1 row and storage limits](https://developers.cloudflare.com/d1/platform/pricing/). Check CPU on cold key fetches and read cost for long subscription histories before public rollout. Avoid API calls on each expansion.

## Plans and teams

Public GET /v1/plans returns the catalog in src/plans.mjs. GET /v1/quote?plan=Business&period=monthly&seats=20 returns an estimate of 10930 USD cents. Prices are per seat for the entire period, with no checkout. Free and Pro use one seat. Each Business tier prices only the seats in that range.

| Plan or seat numbers | Monthly USD | Yearly USD |
| --- | ---: | ---: |
| Free | 0 | 0 |
| Pro | 3.99 | 34.99 |
| Business 1–19 (minimum order 5) | 5.49 | 49.99 |
| 20–49 | 4.99 | 44.99 |
| 50–99 | 4.49 | 39.99 |
| 100+ | 3.99 | 34.99 |

All remaining routes require a registered account and the same Google authentication as /v1/me.

- POST /v1/trials/Pro starts 14 days. POST /v1/trials/Business starts 30 days with five seats. No body, card or automatic renewal. Each is available once per owner per plan. A previous subscription to that plan or an already used trial returns 409. An active Business seat also blocks starting Pro. Trial time runs continuously from activation.
- GET /v1/team lists the caller's own organization's capacity and numbered assignments. One organization per owner. The owner needs a seat only to use Business features. GET /v1/me returns effective personal access, including any assigned seat. When Business ends the next valid personal grant applies, otherwise Free.
- PUT /v1/team/seat accepts application/json up to 512 bytes. Supply slot (1-based), previous (current holder UUID or null for a vacancy) and memberId (registered BRNV UUID or null to release). For example, assign slot 1 with `{"slot":1,"previous":null,"memberId":"<employee UUID>"}`. Transfer in one request by supplying both UUIDs. The authenticated owner determines the team. On 409 refresh the roster. A member can occupy only one slot per team.
- If capacity shrinks, slots above capacity are inactive. Assignments remain and reactivate if capacity returns. Owners can remove stale assignments while inactive. Multiple Business grants use the largest active capacity.

Direct assignment by UUID is for local testing. Before production add member departure, trial abuse controls and a review of inactive seats before renewal. GET /v1/profile returns desktop plan, status, expiration and limits. Free allows 40 active shortcuts and five writable folders. Null expansion limits mean unlimited. Windows applies personal quotas locally. The Worker never receives personal shortcut data for metering. Expired paid Pro has a three-day desktop grace period, excluding revoked terms, trials and team grants.

## Team invitations

POST /v1/team/invite accepts slot, previous (null for a vacancy) and email. POST /v1/team/respond accepts id and action (accept, decline or cancel). GET /v1/profile includes email and invitations.sent / invitations.inbox. Only verified Google email claims enable address matching. Session identity remains the Google subject. The invited address must match exactly after trimming and lowercasing. The server attempts automatic notification after reserving a seat when mailReady is true.

Migration 0003 adds reservations and the accepted address on each seat. The server checks availability, current holder and Business capacity again on acceptance. Scheduled cleanup runs at 03:17 UTC. Keep triggers in the deployment config.

### Transactional mail

Apply migration 0004 before deploying. Without mail settings, in-app invitations continue working. Configure one transport only. Never commit credentials or send them to desktop clients.

- For Brevo, verify the sender and enable transactional mail. Use Wrangler secret put for INVITE_FROM and BREVO_API_KEY with the live config, entering each value at the prompt. Never set secrets on the command line.
- For Cloudflare Email Sending, use a verified sending domain, INVITE_FROM and a send_email binding named EMAIL. The free plan is restricted to account-verified destination addresses. A binding takes precedence over Brevo.
- POST /v1/team/retry takes the invitation id and optional language. Only the original owner with the same verified email can retry. Accepted messages cannot be resubmitted. No automatic replay of old invitations occurs when enabling a sender. An uncertain timeout requires a 15 minute wait. Provider acceptance does not prove delivery.
- Limits over 24 hours are 3 attempts per recipient, 100 per owner and 300 for the service, with a minimum 60 seconds between attempts per recipient. Use an isolated test configuration with synthetic addresses to test failures and duplicates. Do not send live tests without recipient authorization.

### Chrome profile

POST /v1/chrome accepts an opaque Google access token only for the published Chrome client and identity scopes. The extension requests openid and userinfo.email separately from Drive. The Worker verifies the token directly with Google before using the subject to find or register the same account as Windows. The response is limited to accountId, verified email when available and the effective desktop grant. Chrome credentials cannot manage subscriptions, members or shared folders. No checkout or payment data is involved.

Apply migrations/0006_display_name.sql before deploying. PUT /v1/profile/name takes accountId and displayName from an authenticated desktop user. A verified Google name seeds a missing display name on desktop profile load. The conditional update never replaces a saved nickname. Blank resets to the available Google name. GET /v1/profile and POST /v1/chrome return displayName. Apply 0007_avatar.sql before deploying photo support. PUT /v1/profile/avatar accepts accountId and avatar (base64 160px JPEG or null to reset). X-BRNV-Market selects fixed UAH for UA, EUR with USD numerals for euro area countries and USD elsewhere. Business discounts apply to seats in each tier. Never use the client region as billing authority.

### Operator-managed plan preview

Apply migration 0008 before deploying. Only an operator may enroll a test account in plan_previews with a fixed UTC expiry in milliseconds. Enrollment alone does not change rights. GET /v1/profile reports preview eligibility and revision. PUT /v1/profile/plan requires a desktop identity, matching accountId, revision, plan, period, seats, currency and totalCents. The server verifies the price, reserved slots and revision in the change flow. Never accept enrollment, credit, deadline or paid events from clients.

This is a non-billing simulation. Month and year select price examples only. No charges, renewal, proration or monetary credit. Business grants the preview owner access in addition to the selected staff seats. External team memberships remain independent. Staff assignments, invitations and shared data are real, and persist after expiry. Remove test assignments before expiry to avoid their reuse under an underlying or future Business term. Expiry restores any remaining original terms, without pausing their clocks. Any provider history disables the preview. Chrome sees updated access on its next profile refresh.

## Browser administration

Apply 0009_admin.sql after 0008 and before deploying this Worker. No owner is created by migrations. Verify the signed-in desktop account ID independently before inserting that one ID and role owner into admin_roles through a trusted D1 operator session. Never bootstrap by display name, email prefix, first login or a public endpoint. A partial unique index restricts ownership to one account. Recovery and ownership transfers require a trusted database operator and deletion of outstanding sessions.

Launch from Profile in Windows. The desktop uses its existing Google identity to request a single-use ticket lasting 60 seconds. The browser removes the fragment and exchanges it for a 30-minute Secure, HttpOnly, SameSite=Strict cookie. D1 stores only digests. Do not copy launch links or share a signed-in Windows account. The browser has separate logout. Never log the launch URL, tokens, cookies or request bodies. The public /admin shell contains no account data. All reads and mutations require a same-origin POST and a current staff role. Removing or changing a role invalidates existing sessions and pending tickets.

- Staff may read the directory, entitlements and team rosters.
- Moderators may also suspend or resume ordinary accounts on this Worker. This does not erase data, disable offline editing, invalidate cached offline grants immediately or disable personal Google Drive.
- The owner can manage staff, grant or withdraw one complimentary term per account, extend an existing trial, release team seats, cancel invitations and edit regional list prices. Complimentary Business terms provide seats, not an automatic personal seat. Manual access is separate from billing, trial and preview records. Prices are hundredths of the selected currency. Prices do not charge anyone.
- The audit page shows the latest 100 actions. Audit data currently has no scheduled deletion. Establish a retention policy before public release.

Run npm test for local D1 integration tests. To include a browser smoke test, provide Playwright and Chrome and set BRNV_ADMIN_UI=1. The test routes all dashboard requests to the isolated Worker and uses synthetic accounts.

### Owner analytics

Apply 0010_analytics.sql after 0009 before deploying the Worker. Keep scheduled cleanup enabled. The owner dashboard reads aggregate D1 results through the existing authenticated admin route. Windows and Chrome POST /v1/activity without login, cookies or authorization. The Worker validates the two allowed fields, derives country and UTC day, and deduplicates installations. These public, self-reported counts are estimates, can be spoofed, and must never drive billing. Monitor Worker and D1 usage and rate-limit abusive traffic before public rollout. Days before migration have no coverage. The settlement ledger is reserved for verified transactions and has no public write endpoint. No payment processing is connected.

### macOS readiness

Apply 0011_macos.sql as one migration after 0010. It widens the activity platform constraint and retains the original days, digests and country codes. The owner dashboard displays macOS separately. Public activity labels never grant access.

Keep GOOGLE_CLIENT_IDS for the current Windows desktop audiences. Leave MACOS_GOOGLE_CLIENT_ID unset until a dedicated desktop OAuth client is provisioned. Set it to one distinct Google client ID in the live Worker configuration when ready. Do not put that ID in the Windows list. The Worker verifies the audience and checks that any presenter belongs to the same desktop platform. Chrome keeps its separate login route.

A future Mac client uses POST /v1/account and GET /v1/profile with its Google ID token. The profile returns platform from the verified audience and desktop.desktopPlatforms for plan portability. Reuse the same Google subject, trial history, billing records, limits, and Business seat across desktop clients. Never grant a new trial or create a seat per device. Use the existing shared library API with X-BRNV-Shared-Version 2. Daily activity is separately opt-in with a fresh installation UUID per device and platform macos. No Mac client is shipped. Test real OAuth, Drive file sharing and revocation before enabling the client.

### Profile devices

Apply 0012_devices.sql before the Worker upgrade. Older clients must update and sign in again. All account calls need a verified Google bearer token plus X-BRNV-Device (64 lowercase hex characters, stable for one login only). Only explicit account registration or Chrome login sends X-BRNV-Login 1. Never attach these headers to Drive, analytics, or logs. For macOS generate a fresh random handle on interactive sign-in and keep it in Keychain. HTTP 410 ends the local session. Automatic retries must never set the login header.

GET /v1/profile lists sessions. POST /v1/devices/revoke takes accountId and target (session UUID, current or all). Chrome uses POST /v1/chrome with X-BRNV-Logout and X-BRNV-Account on its restricted token route. Session handles alone authorize nothing. The Worker blocks subsequent calls after revocation. Requests already in flight can complete. This does not revoke Google credentials or prevent an explicit new sign-in. Test accounts in Miniflare exercise both clients and admin cookie invalidation.
