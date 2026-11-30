# AdNexus

**Multi-tenant ad-performance analytics for agencies.** AdNexus ingests campaign data from Google and Meta, enforces tenant isolation in the database itself, and turns 540+ daily campaign rows into sub-second dashboards, attribution models, anomaly detection and a natural-language assistant.

**Live demo:** [ad-ledger-xi-steel.vercel.app](https://ad-ledger-xi-steel.vercel.app)

---

## Why it is interesting

- **Isolation is enforced by SQL Server, not by application filters.** Row-Level Security with `SESSION_CONTEXT('TenantId')` makes another agency's rows invisible even to a query that omits `WHERE TenantId`.
- **Sub-second reports on a 1 vCPU-class cloud database.** The original dashboards took 15–50 seconds. Profiling `sys.dm_exec_requests` found 23–25 s `RESOURCE_SEMAPHORE` waits from oversized hash-join memory grants; `OPTION (LOOP JOIN, MAXDOP 1)`, a single batched round-trip and an L1/L2 cache brought fresh ranges to ~1.3 s and repeats to 4–9 ms.
- **No dependency on a side-car analytics service.** Attribution (including exact Shapley values) and the assistant's rules parser run in-process, so the EC2 deployment is a single container.

---

## Architecture

```mermaid
flowchart LR
    U[Browser] -->|HTTPS| V[Vercel<br/>Vue 3 SPA + API proxy]
    V -->|/api/v1/*| E[AWS EC2 · Sydney<br/>Docker · .NET 10 API]
    E -->|Dapper + RLS session context| R[(AWS RDS · Sydney<br/>SQL Server)]
    E -. optional .-> C[(Redis<br/>L2 report cache)]
    E --> M[IMemoryCache<br/>L1 report cache]
```

| Layer | Responsibility |
| --- | --- |
| Vercel | Static SPA hosting, SPA rewrite fallback, same-origin `/api` proxy to EC2 |
| .NET 10 API | JWT-cookie auth, RBAC policies, reports, attribution, assistant, user administration |
| SQL Server | Schema, RLS tenant policy, campaign facts, seeded demo tenants |
| Cache | 60 s `IMemoryCache` L1 per tenant + data version; optional Redis L2 |

---

## Core capabilities

| Capability | What it does |
| --- | --- |
| Multi-tenant analytics | Two seeded tenants share identical external campaign IDs, proving isolation |
| Role-Based Access Control | `Admin`, `Analyst`, `Viewer` enforced by server policies and mirrored in the UI |
| Row-Level Security | `sec.TenantPolicy` block/filter predicates on every tenant-scoped table |
| Dashboard reporting | Totals, previous-period deltas, daily series, publisher/device breakdown, histogram, freshness |
| Attribution | First-touch, last-touch, linear, time-decay and exact Shapley, computed in-process |
| Anomaly detection | Rolling 14-day median/MAD scoring, surfaced per campaign |
| Natural-language assistant | Deterministic rules parser maps plain-English questions to validated report specs |
| CSV export | Analyst/Admin export of the current campaign query |
| User administration | Admins create Analyst/Viewer accounts inside their own tenant |

---

## Technology stack

| Area | Technology |
| --- | --- |
| Frontend | Vue 3, TypeScript, Vite, Pinia, Vue Router, Element Plus, Apache ECharts |
| Backend | .NET 10, ASP.NET Core minimal-host controllers, Dapper, FluentValidation, Serilog |
| Auth | JWT bearer token in an HttpOnly, SameSite=Strict cookie; ASP.NET Core Identity password hasher |
| Data | SQL Server 2022, row-level security, versioned SQL migration scripts |
| Caching | `IMemoryCache` L1, Redis L2 (optional) |
| Cloud | Vercel (SPA + proxy), AWS EC2 Docker container, AWS RDS SQL Server |
| Quality | xUnit + Reqnroll BDD specs, Vitest, Playwright, OpenAPI contract check, ESLint, `vue-tsc` |

---

## Performance engineering (measured)

The production dashboards originally queued behind `RESOURCE_SEMAPHORE` on a 2 vCPU / ~1 GB RDS instance. Each fact-table query requested a hash-join memory grant far larger than the instance could satisfy, so it waited ~23–25 s while using ~16 ms of CPU.

| Change | Effect |
| --- | --- |
| `OPTION (LOOP JOIN, MAXDOP 1)` on fact joins | 25.6 s → 0.67 s for the same parameterized query |
| Single-batch `SummaryAsync` via `QueryMultipleAsync` | Six summary result sets in one round-trip instead of six |
| `IMemoryCache` L1 (60 s, keyed by tenant + data version) | Repeats 4–9 ms; Redis remains optional |
| 15 s cached `DataVersion` | Removes a per-request tenant lookup from the live poll |
| In-process Shapley attribution | Removes the side-car HTTP dependency and its timeout |

| Endpoint (30-day range) | Before | After |
| --- | --- | --- |
| `GET /api/v1/dashboard/summary` | 31.1 s | 1.37 s fresh · 4–9 ms cached |
| `GET /api/v1/campaigns` | 25.9 s | 1.07 s |
| `GET /api/v1/dashboard/breakdown` | 8.0 s | 1.39 s |
| `GET /api/v1/anomalies` | 21.3 s | 0.86 s |
| `GET /api/v1/attribution` (all five models) | 503 | 200 in 0.44–1.16 s |

> RDS is intentionally small in this demo; the first DB-heavy request after a cold start is slower (~10 s) while connection pools and plan caches warm.

---

## Role-Based Access Control

| Capability | Admin | Analyst | Viewer |
| --- | :---: | :---: | :---: |
| Overview, campaigns, campaign detail | ✅ | ✅ | ✅ |
| Attribution | ✅ | ✅ | ✅ |
| Anomalies | ✅ | ✅ | — |
| Natural-language assistant | ✅ | ✅ | — |
| CSV export | ✅ | ✅ | — |
| Data sources & sync | ✅ | — | — |
| Settings / create users | ✅ | — | — |

Demo accounts (the live login page fills these with one click):

| Email | Role | Tenant |
| --- | --- | --- |
| `admin@northwind.test` | Admin | Northwind Media |
| `analyst@northwind.test` | Analyst | Northwind Media |
| `viewer@northwind.test` | Viewer | Northwind Media |
| `admin@bluepeak.test` | Admin | Bluepeak Agency |

Passwords are seeded from the `SEED_PASSWORD` environment variable; see `.env.example`.

---

## Key API endpoints

| Method | Path | Access | Purpose |
| --- | --- | --- | --- |
| `POST` | `/api/v1/auth/login` | Public | Sign in, set session cookie |
| `GET` | `/api/v1/auth/me` | Authenticated | Current user, role, tenant |
| `POST` | `/api/v1/auth/logout` | Authenticated | Clear session cookie |
| `GET` | `/api/v1/dashboard/summary` | All roles | Totals, series, split, freshness, anomalies |
| `GET` | `/api/v1/dashboard/breakdown` | All roles | Spend share by dimension |
| `GET` | `/api/v1/dashboard/histogram` | All roles | Spend distribution |
| `GET` | `/api/v1/dashboard/live` | All roles | Data version for live refresh |
| `GET` | `/api/v1/campaigns` | All roles | Filtered, sorted, paged campaign table |
| `GET` | `/api/v1/campaigns/{id}` | All roles | Campaign detail and ads |
| `GET` | `/api/v1/campaigns/export.csv` | Admin, Analyst | CSV export |
| `GET` | `/api/v1/attribution` | All roles | Five attribution models |
| `GET` | `/api/v1/anomalies` | Admin, Analyst | Rolling MAD anomalies |
| `POST` | `/api/v1/assistant/query` | Admin, Analyst | Plain-English report query |
| `GET` | `/api/v1/users` | Admin | Accounts in the caller's tenant |
| `POST` | `/api/v1/users` | Admin | Create an Analyst or Viewer |
| `GET` | `/health/live`, `/health/ready` | Public | Liveness and database readiness |

The contract lives in [`contracts/openapi.yaml`](contracts/openapi.yaml); `web/src/api/schema.d.ts` is generated from it and verified by `npm run contract:check`.

---

## Repository layout

```text
src/
  AdLedger.Api/          ASP.NET Core API (auth, reports, analytics, users)
  AdLedger.Core/         Domain records and role contracts
  AdLedger.Data/         Dapper repositories, SQL scripts, seeder
  AdLedger.Migrator/     Schema + RLS + seed runner
  AdLedger.Worker/       Ingestion worker
web/                     Vue 3 SPA (pages, stores, typed OpenAPI client)
tests/AdLedger.Specs/    xUnit + Reqnroll acceptance specs
contracts/openapi.yaml   Source of truth for the HTTP contract
```

Project, assembly and database names keep their original `AdLedger` identifiers so existing deployments, SQL schemas and JWT settings stay compatible; the product is branded **AdNexus**.

---

## Local development

**Prerequisites:** .NET 10 SDK, Node 22+, Docker.

```bash
# 1. Backend dependencies
cp .env.example .env                  # set MSSQL_SA_PASSWORD, SQL_APP_PASSWORD, SEED_PASSWORD
docker compose up -d sqlserver
dotnet run --project src/AdLedger.Migrator
dotnet run --project src/AdLedger.Api --urls http://127.0.0.1:8080

# 2. Frontend
cd web
npm ci
npm run dev                           # http://127.0.0.1:5173
```

Set `VITE_USE_MOCKS=true` in `web/.env.development` to run the SPA entirely against MSW fixtures without a backend.

### Tests and checks

```bash
dotnet build AdLedger.slnx
dotnet test AdLedger.slnx

cd web
npm run contract:check                # OpenAPI paths + generated types in sync
npm run typecheck
npm test
npm run build
```

---

## Deployment

**Frontend:** push to `main`; Vercel builds `web/` and rewrites unknown paths to `index.html` while proxying `/api/*` to the API host (`web/vercel.json`).

**API:** a multi-stage `Dockerfile` publishes the .NET 10 API and runs it on port 8080 inside the `adledger` container behind a host port mapping.

Required environment variables (placeholders — never commit real values):

```text
ConnectionStrings__App=Server=<rds-host>,1433;Database=AdLedger;User Id=<user>;Password=<password>;TrustServerCertificate=true;Encrypt=false
JWT_SIGNING_KEY=<at-least-32-random-characters>
Jwt__Issuer=AdLedger
Jwt__Audience=AdLedger
DEMO_TODAY=<yyyy-mm-dd>
SEED_PASSWORD=<demo-seed-password>
```

`ANALYTICS_URL` and `REDIS_CONNECTION` are optional; without them the API computes attribution and assistant parsing in-process and uses the in-memory report cache.
