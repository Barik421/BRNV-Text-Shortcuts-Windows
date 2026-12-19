# BRNV accounts and subscriptions

The Windows profile uses the Cloudflare preview at https://brnv-accounts.brnv-accounts.workers.dev. The live D1 database is separate from local development. No checkout or payment adapter is enabled. The initial desktop build stays free. Google Drive sync runs independently. A BRNV account does not require granting this API access to Drive.

## Run locally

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

For this preview the ignored wrangler.live.local.jsonc file selects the remote D1 ID, workers.dev and the desktop Google client ID. Keep wrangler.jsonc local. Use the private config explicitly for remote migrations and deployments. Before general release separate production from staging. Require HTTPS, request limits and redacted infrastructure logs. Check deletion, retention, recovery, identity switching and real Google sign-in. Windows uses browser sign-in with openid and PKCE. Windows reads GET /v1/profile for personal access, remaining trial eligibility, price tiers and the owner roster. Confirming a trial or seat change sends one mutation followed by a fresh read. Reopen Profile to reconcile an interrupted request. The free desktop provider remains active. Verify provider events and offline access policy before enforcing paid features. Do not grant paid access from local flags or synced files.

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

Direct assignment by UUID is for local testing. Before production add invitation acceptance, member departure, trial abuse controls and a review of inactive seats before renewal. No Free usage quotas are enforced.
