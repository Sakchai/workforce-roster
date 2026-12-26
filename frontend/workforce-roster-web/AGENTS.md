<!-- BEGIN:nextjs-agent-rules -->

## This is NOT the Next.js you know

This version has breaking changes — APIs, conventions, and file structure may all differ from your training data. Read the relevant guide in `node_modules/next/dist/docs/` (resolved from this file's directory; in monorepos the `next` package may not be visible from the repo root) before writing any code. Heed deprecation notices.

This block is written and re-added by `next dev` — verify at `node_modules/next/dist/server/lib/generate-agent-files.js`. Removing it from a diff only re-creates the uncommitted change; committing it with your work keeps the tree clean.

<!-- END:nextjs-agent-rules -->

<!-- BEGIN:nextjs-agent-upgrade -->

## Next.js upgrade reminders

Upgrade reminders emitted by this project's installed Next.js CLI during `next dev` or `next build` are part of the `experimental.agentUpgrade` workflow. Follow these reminders' instructions while respecting user instructions declining upgrades.

<!-- END:nextjs-agent-upgrade -->

## Workforce Roster Frontend Rules

- **Stack**: Next.js `16.5` (App Router, `src/`, `@/*` alias), React `19`, TypeScript `5`, Tailwind CSS `4`.
- **Skill Reference**: Always read `../../.agent/skills/nsp-frontend/SKILL.md` before building or modifying pages, roster matrices, or API clients.
- **API Integration & Server Actions (`src/actions/*.actions.ts`)**:
  - All backend calls MUST be implemented as `'use server'` Server Actions under `src/actions/<domain>.actions.ts` (e.g., `auth.actions.ts`, `nurse.actions.ts`, `roster.actions.ts`, `capacity.actions.ts`, `leave.actions.ts`, `swap.actions.ts`, `solver.actions.ts`) with unit tests in `src/actions/__tests__/`, following the `qnet-storefront/src/actions` pattern. Binary downloads (such as Roster Excel `.xlsx` export) use server-only Next.js Route Handlers (`src/app/api/rosters/[periodId]/export/route.ts`).
  - Server Actions call versioned backend endpoints (`/api/v1/...`) through a server-only helper in `src/lib/api.ts` using server-only env vars `API_BASE_URL` (default `http://localhost:5175`) and `WORKFORCE_API_KEY` (sent via `x-functions-key` header). **Never** call backend URLs directly from `'use client'` components or expose keys via `NEXT_PUBLIC_*`.
  - Call `revalidatePath(...)` inside mutating Server Actions and return structured result objects (including `validationWarnings` on HTTP `400` and conflict flags on HTTP `409`).
  - Keep TypeScript DTOs in `src/types/roster.ts` strictly aligned with `backend/WorkforceRoster.Api` JSON responses.
- **UI & Domain Rules**:
  - Fetch initial page data in Server Components (via Server Actions); isolate interactive roster grids, filters, and modals in `'use client'` components.
  - Use the shared `ConfirmDialog` (`Yes` / `No`) before Clear & Auto-Schedule (`/rosters/[periodId]`), Delete (`/nurses`), Approve/Reject (`/leaves`), and Admin Force Overrule (`/swaps`).
  - In `/rosters/[periodId]`, display `✓` in the Month combo box only when `assignmentCount > 0`.
  - Enforce same-role filtering in `/swaps`, display orange overrule indicators on overruled shift cells, and require a non-empty `overruleReason` in the Admin `Force Overrule` modal.
  - Surface backend `400` `ValidationWarnings` and `409` concurrency conflicts clearly to the user.
- **Dependency Security & CVE Scanning (`scripts/scan-cve.mjs`)**:
  - Maintain `scripts/scan-cve.mjs` (OSV.dev batch scanner reading `package-lock.json` and writing `cve-report.json`, matching `qnet-storefront/scripts/scan-cve.mjs`) and wire `"scan:cve": "node scripts/scan-cve.mjs"` in `package.json`.
  - Run `node scripts/scan-cve.mjs` after adding/updating dependencies and before release; resolve reported CVEs via upgrades or `package.json` `overrides`, and keep `cve-report.json` gitignored.
- **Docker Deployment**:
  - Keep `output: "standalone"` enabled in `next.config.ts` so [Dockerfile](./Dockerfile) (`node:22-bookworm-slim`, non-root `nextjs` user) can run `node server.js` on port `3000`.
  - In `docker-compose.yml`, `API_BASE_URL` is set to `http://backend:8080` and `WORKFORCE_API_KEY` is injected server-side.
- **Verification**: Run `npm run lint`, `npm run build`, `node scripts/scan-cve.mjs`, and (when changing build/Docker config) `docker compose build frontend` before finishing frontend changes.
