# Rules for the coding agent

Copied from `docs/SPEC.md` section 1. These rules are binding.

1. `docs/SPEC.md` is the source of truth. If it is wrong or ambiguous, stop and ask. Record approved changes in `docs/DECISIONS.md`.
2. Do only the current milestone. Add no features, services or libraries outside this spec.
3. At scaffold time, choose the latest stable patch of each listed version, pin it and commit lock files.
4. Write tests with the code. Never delete, skip or weaken a test to make it pass.
5. Finish each milestone by running every gate command and pasting the real output. Say plainly what failed or was not run.
6. Never invent benchmark numbers, accuracy figures or screenshots.
7. Keep secrets in `.env`; commit only `.env.example`.
8. Commit in small steps.

For the author: the project earns its rating only if it runs, is tested and can be explained.
Read the merge procedure, the row-level security script and the attribution code line by line.

## Current state

- **M0 (partial)**: repository, docs, contract, CI skeleton, `compose.yaml` written. The `docker compose up`
  half of the gate cannot run here (Docker daemon not started) and the .NET projects are not scaffolded
  because no .NET SDK is installed. See `docs/DECISIONS.md`.
- **M1 (built)**: OpenAPI contract, deterministic fixtures, every page and state on MSW, typed client,
  Vitest suite, contract check, Playwright capture spec. The UI was not formally approved; the flaw-audit
  remediation request covered frontend fixes (D7) and authorised M2.
- **M2 (built)**: `src/AdLedger.{Api,Core,Data,Migrator}`, DbUp migrations (schema, RLS policy, app login),
  two-tenant seed, JWT-in-HttpOnly-cookie auth with the Identity password hasher, server-side role
  policies, login rate limit and lockout, `X-Requested-With` check, correlation IDs with JSON logs,
  Reqnroll BDD on a Testcontainers SQL Server and unit tests. `dotnet test AdLedger.slnx` passes 30 tests.

Environment: the .NET 10 SDK is installed inside `.dotnet/` (git-ignored) because the machine has none
system-wide; Docker Desktop must be running for the migrator, the API and the tests. Redis cannot bind host
port 6379 on this machine (another project holds it) — see D8 in `docs/DECISIONS.md`.

M3 (ingestion) is next; do not start it without the M2 gate being accepted.
