---
name: nsp-frontend
description: >-
  Use this skill when building or modifying Next.js 16 App Router pages, TypeScript
  DTOs, API client helpers, or interactive Tailwind CSS 4 roster matrix, capacity,
  leave, and shift-swap components in frontend/workforce-roster-web.
---

# Frontend Skill (Next.js 16 + React 19 + TypeScript + Tailwind CSS 4)

## When to Use
- Creating or editing routes under `frontend/workforce-roster-web/src/app/`.
- Building interactive roster grids, shift cells, coverage footers, leave tables, or swap/overrule modals.
- Updating TypeScript DTOs in `src/types/roster.ts` or API fetch helpers in `src/lib/api.ts`.

## Stack & Framework Notes
- **Versions**: Next.js `16.5`, React `19`, TypeScript `5`, Tailwind CSS `4` (`@tailwindcss/turbopack`), ESLint `10`.
- **Path Alias**: `@/*` maps to `./src/*`.
- **Next.js 16 Breaking Changes**: Before using route params, `searchParams`, cookies, headers, or caching APIs, check `frontend/workforce-roster-web/node_modules/next/dist/docs/` (e.g., `params` and `searchParams` are async Promises in modern App Router).

## Recommended Structure (`src/`)
- `src/app/` — App Router layouts, pages, and loading/error boundaries.
- `src/actions/` — `'use server'` Server Actions grouped by domain (`roster.actions.ts`, `capacity.actions.ts`, `leave.actions.ts`, `swap.actions.ts`, `solver.actions.ts`) with unit tests in `src/actions/__tests__/<domain>.actions.test.ts` (following the `qnet-storefront/src/actions` pattern).
- `src/components/` — Reusable UI and `'use client'` feature components (`roster/`, `capacity/`, `leaves/`, `swaps/`).
- `src/lib/api.ts` — Server-only typed fetch wrapper (used exclusively by `src/actions/*.actions.ts`) targeting `${process.env.API_BASE_URL ?? "http://localhost:5175"}/api/v1` and attaching `x-functions-key` from server-only `process.env.WORKFORCE_API_KEY` (plus `X-Api-Version: 1.0`).
- `src/types/roster.ts` — Shared TypeScript interfaces/unions matching C# API DTOs verbatim.
- `scripts/scan-cve.mjs` — OSV.dev dependency vulnerability scanner (matching `qnet-storefront/scripts/scan-cve.mjs`).

## Server Actions Pattern (`src/actions/*.actions.ts`)
- Every frontend-to-backend request (reads and mutations) MUST go through a `'use server'` file in `src/actions/`.
- Naming convention: `<domain>.actions.ts` exporting typed async functions (e.g., `getRosterAction`, `submitLeaveAction`, `requestShiftSwapAction`, `triggerSolveAction`).
- Each action should:
  1. Resolve server-only config (`API_BASE_URL`, `WORKFORCE_API_KEY`) via `src/lib/api.ts` — never accept API keys or `isAdmin` trust flags from client input.
  2. Return a structured typed result (`{ ok: boolean; data?: T; message?: string; status?: number; validationWarnings?: ValidationWarning[] }`) so client UIs cleanly render HTTP `400` `ValidationWarnings` and HTTP `409` concurrency conflicts.
  3. Call `revalidatePath(...)` after successful mutations (e.g., `/rosters/[periodId]`, `/leaves`, `/swaps`, `/capacity`).
- Mirror each action file with unit tests in `src/actions/__tests__/<domain>.actions.test.ts`.

## Dependency CVE Scanning (`scripts/scan-cve.mjs`)
- Include `scripts/scan-cve.mjs` to extract installed package versions from `package-lock.json` (supporting lockfileVersion 1, 2, and 3, with fallback to `package.json`), batch-query `https://api.osv.dev/v1/querybatch` (500 packages/batch), fetch details from `https://api.osv.dev/v1/vulns/<id>`, print a console table (`Package`, `Current_Version`, `CVE_or_Advisory`, `Severity`, `Fixed_In`, `Summary`), and write `cve-report.json`.
- Expose `"scan:cve": "node scripts/scan-cve.mjs"` in `package.json` and add `cve-report.json` to `.gitignore`.
- Run `npm run scan:cve` after adding/upgrading packages and before merging; fix vulnerabilities via dependency updates or `package.json` `overrides`.

## Key Pages & Feature Requirements
1. **`/capacity` (Admin-Only Ward Headcount Calculator)**:
   - Displays current headcount vs. minimum vs. recommended headcount for management-only `HeadNurse`, `RN Shift Lead (10+y)`, `RegisteredNurse (8/shift)`, and `NursingAssistant (2/shift)` with adjustable leave buffer `%`.
   - Highlights staffing shortfalls clearly before launching a monthly solve.
2. **`/rosters/[periodId]` (Interactive Roster Matrix)**:
   - **Year / Month Selector**: Combo boxes to switch between saved monthly plans (showing `✓` only when `assignmentCount > 0`) or auto-ensure a new period for Admin via `ensureRosterPeriodAction`.
   - **Ward Management Banner**: Displays `Head Nurse 01` (Mon–Fri Admin, Sat–Sun off, not in shift rotation).
   - **Axes**: Calendar dates (`DateOnly`) on the X-axis; shift-eligible nurses grouped by RN Experience Tier (`10+ ปี Shift Lead`, `5–10 ปี`, `3–4 ปี`, `0–2 ปี`) and `NursingAssistant` on the Y-axis.
   - **Cells**: Color-coded by shift type (`DAY 07:00-15:00`, `EVE 15:00-23:00`, `NGT 23:00-07:00`), `★` Shift Lead indicator, lock icon for `isLockedByAdmin`, and an **orange badge** (with tooltip showing `overruleReason`, admin, and timestamp) for overruled cells.
   - **Coverage Footer**: Live per-day/per-shift coverage counters (`Lead 1/1`, `RN 8/8`, `NA 2/2`) with visual warning states whenever any requirement is unmet.
   - **Excel Export**: Toolbar button downloading `.xlsx` via server-side Route Handler `/api/rosters/[periodId]/export` (streams `ClosedXML` workbook without exposing `WORKFORCE_API_KEY`).
   - **Solver Controls & Confirm Dialog**: If `assignments.length > 0`, clicking **Clear & Auto-Schedule (CP-SAT)** MUST open `ConfirmDialog` (`Yes` / `No`, with optional `Include Admin-locked cells` checkbox) before calling `clearRosterAssignmentsAction` + `triggerSolveAction`.
3. **`/nurses` (Admin-Only Manage Nurses — `CMS_Enhancement/businessTool` Pattern)**:
   - Debounced search (`300ms`), Department / Role / ExperienceTier filters, sortable table columns, server-side pagination (`10`/page), `+ Add Nurse` / `Edit` modal dialog with live auto-calculated `YearsOfExperience` & `ExperienceTier` preview from `HireDate`, and `ConfirmDialog` (`Yes` / `No`) before Delete (safe soft-delete when history exists).
4. **`/leaves` (Leave Management)**:
   - Submit leave request form (`Sick`, `Personal`, `Vacation`, `Maternity`, `Emergency`) with date range validation.
   - Admin approve/reject table showing status badges and requiring `ConfirmDialog` (`Yes` / `No`) before Approve or Reject.
5. **`/swaps` (Shift Swaps & Admin Overrule)**:
   - **Same-Role Filtering**: Filter target nurse dropdown strictly to nurses with the identical `role` as the requester.
   - Display structured `ValidationWarnings` returned by HTTP `400` responses (including `SHIFT_LEAD_MISSING` and cross-month `TURNAROUND_VIOLATION`).
   - **Admin `Force Overrule` Modal + Confirm Dialog**: Visible only when `isAdmin === true`; requires a non-empty `overruleReason` and final `ConfirmDialog` (`Yes` / `No`) confirmation before submission.

## Component & State Guidelines
- Fetch initial data in Server Components where possible; pass serialized props into focused `'use client'` components for grid interactions, modals, filters, and form state.
- Handle HTTP `409 Conflict` (optimistic concurrency `xmin` mismatch) by alerting the user and refreshing the latest roster state rather than failing silently.
- Keep `src/types/roster.ts` strictly aligned with C# JSON camelCase serialization (`role`, `isAdmin`, `isLockedByAdmin`, `overruleReason`, `validationWarnings`, `rowVersion`).

## Verification
Run all checks inside `frontend/workforce-roster-web` before completing any frontend task:
```bash
npm run lint
npm run build
node scripts/scan-cve.mjs
```
For Docker Desktop deployment, keep `output: "standalone"` in `next.config.ts` and verify with `docker compose build frontend` from the repo root.

## Anti-Patterns
- Do **NOT** put `'use client'` on top-level `page.tsx` files when initial data can be loaded in a Server Component.
- Do **NOT** call `fetch()` against `WorkforceRoster.Api` directly from `'use client'` components; always invoke Server Actions in `src/actions/*.actions.ts`.
- Do **NOT** allow selecting a target nurse of a different role in `/swaps`.
- Do **NOT** submit `forceOverrule: true` without validating a non-empty `overruleReason` in the UI.
- Do **NOT** hardcode `localhost` URLs inside components; always read from `src/lib/api.ts`.
- Do **NOT** expose `WORKFORCE_API_KEY` via `NEXT_PUBLIC_*` or attach `x-functions-key` in client-side code.
- Do **NOT** ignore CVEs reported by `scripts/scan-cve.mjs` or commit generated `cve-report.json` files.
