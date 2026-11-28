# AdLedger

Multi-tenant ad performance analytics for agencies: import campaign data from mock Google and Meta
APIs, trust it after corrections, and analyse it without ever seeing another agency's numbers.

This repository follows `docs/SPEC.md` milestone by milestone. **M1 (frontend) and M2 (security) are
complete**; the API serves authentication, role policies and one tenant-scoped read, and every report
endpoint still comes from the mock API until M3 and M4 — see [Status](#status) and `docs/DECISIONS.md`.

## Quick start (frontend, M1)

Requirements: Node 22+ (tested on 24.11.1).

```bash
cd web
npm ci
npm run dev          # http://127.0.0.1:5173
```

The app runs on mock data (`VITE_USE_MOCKS=true` in `web/.env.development`) through MSW, so no backend is
needed. Demo accounts share the password `AdLedger!2026`:

| Email | Role | Tenant |
| --- | --- | --- |
| admin@northwind.test | Admin | Northwind Media |
| analyst@northwind.test | Analyst | Northwind Media |
| viewer@northwind.test | Viewer | Northwind Media |

Role differences are visible immediately: a Viewer has no **Export CSV**, no **Sync** and no **Assistant**.

Mock scenarios, development only: append `?mock=empty`, `?mock=error` or `?mock=slow` to any page URL.

## Quick start (backend, M2)

Requirements: the .NET 10 SDK and a running Docker daemon. This machine has no system-wide SDK, so one is
installed into `.dotnet/` (git-ignored) with Microsoft's `dotnet-install` script; use `./.dotnet/dotnet` or
put it on `PATH`.

```bash
cp .env.example .env            # then set MSSQL_SA_PASSWORD and SQL_APP_PASSWORD
docker compose up -d sqlserver  # SQL Server 2022 Developer
./.dotnet/dotnet run --project src/AdLedger.Migrator   # create schema, RLS, seed
./.dotnet/dotnet run --project src/AdLedger.Api --urls http://127.0.0.1:8080
```

The seed creates two tenants with the **same external campaign ids** so isolation can be proven:

| Email | Role | Tenant |
| --- | --- | --- |
| admin@northwind.test | Admin | Northwind Media |
| analyst@northwind.test | Analyst | Northwind Media |
| viewer@northwind.test | Viewer | Northwind Media |
| admin@bluepeak.test | Admin | Bluepeak Agency |

The password of every seeded account is `SEED_PASSWORD` from `.env` (`AdLedger!2026` in the example).
Endpoints live now: `POST /api/v1/auth/login`, `POST /api/v1/auth/logout`, `GET /api/v1/auth/me`,
`GET /api/v1/campaigns/{id}`, `/health/live`, `/health/ready` and Swagger UI in development.

```bash
./.dotnet/dotnet build AdLedger.slnx
./.dotnet/dotnet test AdLedger.slnx   # starts its own SQL Server container through Testcontainers
```

## Architecture (target)

```
Browser (Vue) --/api--> C# API ------> SQL Server <------ C# Worker ------> Mock Publisher API
                          |               (row-level
                          |                security)
                          +--> Redis          ^
                          |                   |
                          +--> Python service +--> Python service (attribution, parser)
API, Worker, Python --> JSON logs --> Logstash --> Elasticsearch --> Kibana
```

Only C# touches the database. Python receives data, returns results, and is never exposed to the browser.

Repository shape (as built so far):

```
adledger/
  AGENTS.md              rules copied from spec section 1
  README.md
  compose.yaml           SQL Server, Redis, ELK (observability profile)
  docs/ SPEC.md DECISIONS.md
  contracts/openapi.yaml the API contract (16 paths, M1)
  fixtures/              deterministic dataset generator + output
  src/AdLedger.Api/      ASP.NET Core API: cookie auth, role policies, rate limits, JSON logs
  src/AdLedger.Core/     role and user model, password hashing
  src/AdLedger.Data/     Dapper repositories, tenant-aware connection factory, DbUp scripts, seeder
  src/AdLedger.Migrator/ creates the database, applies scripts, seeds both tenants
  tests/AdLedger.Specs/  Reqnroll BDD against a Testcontainers SQL Server
  tests/AdLedger.UnitTests/ hashing, roles, token and policy units
  global.json            opts `dotnet test` into Microsoft.Testing.Platform (xunit v3)
  observability/logstash/pipeline/logstash.conf
  web/                   Vue 3 + TypeScript + Vite + Pinia + Element Plus + ECharts + MSW
    src/{pages,components,stores,api,mocks,styles}
    tests/               Vitest
    e2e/                 Playwright flow + page captures
    scripts/contract-check.mjs
```

## What M1 contains

- **Contract first.** `contracts/openapi.yaml` covers every endpoint the web app calls, including the
  M1 additions `GET /dashboard/breakdown`, `GET /dashboard/histogram` and `GET /dashboard/live`.
  `src/api/schema.d.ts` is generated from it, and `npm run contract:check` fails if the two drift.
- **One typed client.** `openapi-fetch` + generated types. Pages never call `fetch`; they call Pinia
  stores, which call `src/api/endpoints.ts`.
- **Every screen and state.** Login, Overview, Campaigns, Campaign detail, Attribution, Anomalies, Data
  sources, Assistant, plus loading, empty, error-with-Retry, 403, 404 and 429 handling.
- **Deterministic mock data.** `fixtures/generate-dataset.mjs` (fixed seed) produces 90 days to
  `DEMO_TODAY=2026-11-28`, 12 campaigns, 48 ads, 4,320 fact rows, 14 batches, journey attribution for five
  models and spend anomalies computed with the spec's own MAD rule.
- **Design system.** Navy sidebar, indigo accent, Inter, en-IN currency with `—` for null, tabular
  figures, 12 px cards, 8 px controls, 160 ms motion with reduced-motion support, and the spec's palette
  mapped onto Element Plus variables.
- **Live behaviour.** A single poller hits `/dashboard/live` every 5 s, shows Live / Paused /
  Reconnecting, pauses on a hidden tab, slows to 30 s after three failures, and refreshes charts in place
  only when `dataVersion` changes.
- **Accessibility.** Labelled inputs, visible focus, keyboard-operable table sorting and rows, a text
  summary under every chart, and change direction written as an arrow plus a word.

## Status

| Milestone | State | Evidence |
| --- | --- | --- |
| M0 Scaffold | **Partial** | Docs, contract, Compose file, CI (web + backend jobs) written. SQL Server container is healthy; `redis` cannot publish host port 6379 because another project on this machine already holds it (see D8). CI has still never executed |
| M1 Frontend | **Complete** | `npm run gate` passes; Playwright captures at 1440 and 390 px; UI awaiting your approval |
| M2 Security | **Complete** | Schema + RLS migrations, two-tenant seed, cookie auth with hashed passwords, server-side role policies, rate limiting, correlation IDs. `dotnet test AdLedger.slnx`: 30 tests passed |
| M3–M7 | Not started | M3 (ingestion, merge procedure, worker) is next |

### Gate results for M1 (run 2026-11-28 on Windows, Node 24.11.1)

```
npm run contract:check  -> contract check passed: 16 required paths, types in sync with openapi.yaml
npm run lint            -> 0 problems
npm run typecheck       -> vue-tsc --noEmit, no errors
npm run test            -> 10 files, 57 tests passed
npx vite build          -> built successfully
npx playwright test     -> 4 passed (desktop 1440 + mobile 390), including role checks and a
                           no-horizontal-scroll assertion at 390 px
```

Screenshots are real captures: `web/screenshots/desktop-1440/` and `web/screenshots/mobile-390/`.

### Gate results for M2 (run 2026-11-28 on Windows, .NET SDK 10.0.404, SQL Server 2022 in Docker)

```
dotnet build AdLedger.slnx  -> Build succeeded
./.dotnet/dotnet run --project src/AdLedger.Migrator
  -> Upgrade successful, Applied 3 script(s)
  -> Seeded tenants=2 users=4 sources=4 campaigns=12 ads=48
.
  -> total: 30, failed: 0, succeeded: 30
curl http://127.0.0.1:8080/health/live  -> 200
POST /api/v1/auth/login without X-Requested-With -> 400
POST /api/v1/auth/login (analyst)      -> 200, HttpOnly cookie set
GET  /api/v1/auth/me                   -> {"email":"analyst@northwind.test","role":"Analyst","tenantName":"Northwind Media"}
POST /api/v1/auth/logout               -> 204, then GET /auth/me -> 401
GET  /api/v1/campaigns/1  (own)        -> 200
GET  /api/v1/campaigns/7  (Bluepeak)   -> 404 + resource_not_visible warning in the JSON log
GET  /api/v1/campaigns/1  (anonymous)  -> 401
```

## Not built yet

- The worker, mock publisher and Python service (M3, M5, M7).
- The merge procedure, ingestion flow and CSV export from SQL (M3, M4).
- Redis caching, ELK/Kibana dashboards, benchmarks and image publishing (M4, M6).
- Attribution, anomaly detection and the assistant are **demo data** on their pages, clearly labelled, as
  section 9 allows until M5 and M7.

## Design trade-offs

- **Shapley** is computed exactly over channel sets, so it is order-independent; with five channels there
  are 32 sets, which the Python service can enumerate without approximation.
- **Corrections** insert a new metric row and move a pointer rather than updating in place, so a restated
  spend keeps history while totals stay correct. Replaying a batch changes nothing.
- **Caching** keys include the tenant's `dataVersion`, so a corrected report can never be served from a
  stale entry.
- **Live updates** are a cheap version poll, not a websocket: one request per 5 s returns three small
  fields, and charts refetch only when the version moves.

## Known limitations

- Frontend bundle is ~1.0 MB (Element Plus full import + ECharts). Acceptable for the MVP; if it matters,
  switch Element Plus to per-component imports.
- The M1 fixtures contain Northwind Media only. The seeded Bluepeak Agency tenant arrives with M2, where
  tenant isolation is tested against SQL Server rather than mocks.
- The stacked "Rows by action" chart needs six series but the palette defines five; a sixth muted tone is
  used for "Rejected" (see `docs/DECISIONS.md`).

## Demo script (3 minutes, once the backend lands)

1. Sign in as `admin@northwind.test`; show Overview totals and freshness.
2. Open Data sources, start a sync, watch the batch go queued → running → succeeded.
3. Use the mock publisher admin endpoint to restate one campaign's spend.
4. Return to Overview: spend and ROAS change, and the campaign trend shows the anomaly marker.
5. Sign in as `viewer@bluepeak.test` and open the Northwind campaign URL: 404, with a
   `resource_not_visible` warning in Kibana.
6. Show one correlation ID across API and worker logs.

Until M2–M6 exist, steps 2–6 are not demonstrable; only the UI flow on mock data is.

## Credit

The corrections design (insert a new metric row and move a pointer, keeping a clustered columnstore of
facts) is a simplified version of the approach described in DeltaX's writing on columnstore fact tables.
No DeltaX branding or code is used.
