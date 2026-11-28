# Decisions

Approved changes and deviations from `docs/SPEC.md`. Newest first.

## D6 — M1 mock data is a generated fixture set, not hand-written screens

`fixtures/generate-dataset.mjs` produces a deterministic dataset (fixed seed, 90 days ending
`DEMO_TODAY=2026-11-28`, 12 campaigns, 48 ads, 4,320 fact rows) that MSW aggregates for every
endpoint. Spend anomalies in the fixture use the spec's own formula:
`0.6745 × (spend − median) / MAD`, baseline of the previous 14 days, threshold `|score| ≥ 3.5` and
`|spend − median| ≥ max(500, 0.3 × median)`. Three spikes are injected so the Anomalies page and the
campaign-detail markers agree with each other.

Consequence: no screen invents numbers. Identification of the fixture set as demo data is visible in the
shell ("Simulated data"), and on Attribution, Anomalies and Assistant, which are M5/M7 pages.

## D5 — TypeScript pinned to 5.9, not 6.x

The latest stable TypeScript is 6.0.3, but `openapi-typescript@7.13.0` declares `peerDependencies:
typescript ^5.x`. The spec does not pin TypeScript, so 5.9.3 is pinned to keep the contract toolchain
working without `--legacy-peer-deps`.

## D4 — Element Plus, not PrimeVue

Spec section 3 forbids PrimeVue 5. Element Plus 2.x (MIT) is used, with the design tokens mapped to its CSS
variables in `web/src/styles/tokens.css`.

## D3 — Assistant and analytics pages ship on labelled demo data

Until M5 and M7, the Attribution, Anomalies and Assistant pages read the fixture endpoints and carry a
visible demo-data banner, as section 9 permits. The mock assistant parser is deliberately separate from the
real parser that arrives in M7.

## D2 — Repository lives in `adledger/`

The workspace root already holds an unrelated project, so the spec's `adledger/` repository layout is used
as a subdirectory. All paths below `adledger/` follow section 3 exactly.

## D1 — Environment blockers for M0 and M2+

## D7 — Frontend remediation from the flaw audit

- Element Plus is now resolved on demand (`unplugin-vue-components` 32.1.0 +
  `unplugin-auto-import` 21.1.0 with `ElementPlusResolver({ importStyle: false })`);
  `app.use(ElementPlus)` is gone. `element-plus/dist/index.css` is still imported once in `main.ts`, so the
  rendered result is unchanged while the JavaScript is tree-shaken.
- Measured by `vite build` after the change: entry `index` chunk 1,049.35 kB → 114.33 kB
  (gzip 339.48 → 40.30 kB), option builders in `chartOptions` 588.70 → 25.19 kB, and the ECharts runtime in
  its own `echarts` vendor chunk of 565.31 kB (gzip 191.03 kB).
- **The >500 kB warning is not gone.** ECharts is already registered per module (canvas renderer,
  bar/line/pie/scatter, grid/legend/markPoint/tooltip); 565 kB is what that feature set costs at
  `echarts@6.1.0`. The warning limit was not raised, because that would hide the number instead of
  reducing it. Removing the last warning means dropping a chart type or moving charts off ECharts.
- `src/composables/useLive.ts` deleted: nothing imported it, and `AppShell.vue` polls through
  `stores/live.ts`. No test referenced it.
- The login panel no longer claims "Row-level tenant isolation in SQL Server", which no code implements.
  The mock-mode note now says the preview runs on simulated fixture data with no live API.
- The repository is initialised with git inside `adledger/` (the parent workspace folder holds an
  unrelated project), so the tree is tracked and `docs/BENCHMARKS.md` can be filled with measured runs later.

## D8 — .NET 10 installed into the repo, and M2 security layer

- No system-wide .NET SDK existed, so 10.0.404 was installed with Microsoft's `dotnet-install.ps1` into
  `adledger/.dotnet/` (git-ignored, no admin rights, nothing outside the project changed). `global.json`
  opts `dotnet test` into Microsoft.Testing.Platform, which xunit v3 requires on the .NET 10 SDK; it pins no
  SDK version, so any 10.x SDK can still build.
- M2 built: DbUp migrations (tables, `sec.fn_tenant` + `sec.TenantPolicy` with filter **and** block
  predicates on every tenant-scoped table, `adledger_app` login with data/execute rights only), a seeder for
  Northwind Media and Bluepeak Agency that reuses external campaign ids across tenants, cookie auth
  (8 h JWT, HttpOnly, SameSite=Strict, Identity password hasher), server-side `CanExport`/`CanSync`/
  `CanAssistant` policies, 5-per-minute login limit per IP with a 5-failure lockout, `X-Requested-With`
  enforcement on state-changing requests, and correlation-ID JSON logs.
- Two deliberate implementation notes. **RLS applies to the owner login too**, so the seeder sets
  `SESSION_CONTEXT` for each tenant it writes and the seeded counts are read per tenant; a tenant-less count
  correctly returns zero. **`MapInboundClaims = false`** is set on the JWT handler because the default
  mapping rewrites the `email` claim to a WS-Federation URI and `/auth/me` returned empty strings — caught by
  a BDD scenario that now asserts the profile body.
- Only four endpoints of the contract exist so far: login, logout, me and `GET /campaigns/{id}`. The last one
  exists because the M2 gate needs a cross-tenant read that returns 404; the report endpoints stay in M4.
- `redis` could not start: host port 6379 is already published by another project's container on this
  machine. The compose port was **not** changed silently — Redis is unused until M4, and the conflict is
  recorded here.

Measured on this machine on 2026-11-28:

| Requirement | Spec | Found | Consequence |
| --- | --- | --- | --- |
| .NET SDK | .NET 10 LTS | `dotnet` not installed | API, worker, migrator, mock publisher and Reqnroll specs cannot be built |
| Docker daemon | Compose stack | CLI 29.7.2, daemon not running (`dockerDesktopLinuxEngine` missing) | `docker compose up` and all container gates cannot run |
| Python | 3.13 | 3.14.3 | Python service not scaffolded this milestone |

Consequence: **M0 is partial and M1 is complete.** `compose.yaml`, CI, docs and the contract exist; the
`docker compose up is healthy` half of the M0 gate is unverified, and the .NET projects are not scaffolded
because no SDK is present. Backend work is blocked until the SDK and Docker Desktop are available.

## Open questions for the author (not blocking M1)

1. The spec's design section now asks for a navy sidebar and indigo accent (25-page revision). The earlier
   18-page revision described a light-only shell. This build follows the navy sidebar version.
2. `GET /dashboard/breakdown` only documents `by=device`. The Overview's device donut uses it; if a future
   milestone adds other dimensions, the enum can grow without breaking the client.
3. The chart palette lists five colours; the stacked batch chart needs six series. A sixth muted tone
   (`#94A3B8`) was added for "Rejected". Tell me if you would rather merge two actions into "Other".
