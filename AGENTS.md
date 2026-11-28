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
  Vitest suite, contract check, Playwright capture spec.

Do not start M2 until the M1 UI is approved (spec section 9).
