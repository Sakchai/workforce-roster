# AGENT.md — Workforce Roster (Nurse Scheduling Problem)

## Workspace Context
- **Root Path**: `C:\tools\workforce-roster`
- **Backend**: `backend/WorkforceRoster.Api` — C# `.NET 10.0` Web API (`http://localhost:5175` / `https://localhost:7182`), PostgreSQL via EF Core Code-First (`Npgsql.EntityFrameworkCore.PostgreSQL`, `EFCore.NamingConventions`), DI, and `Google.OrTools` (CP-SAT `9.15+`).
- **Frontend**: `frontend/workforce-roster-web` — Next.js `16.5` (App Router, `src/`, `@/*` alias), React `19`, TypeScript `5`, Tailwind CSS `4`.

## Repository Layout
```text
workforce-roster/
├── AGENT.md                         # Master project & domain rules (this file)
├── docker-compose.yml               # Docker Desktop stack (postgres + backend + frontend)
├── .env.example                     # Environment template for Docker Compose
├── .agent/skills/
│   ├── nsp-backend/SKILL.md         # .NET 10 Web API, EF Core PostgreSQL, DI services
│   ├── nsp-solver/SKILL.md          # Google OR-Tools CP-SAT model & BackgroundService
│   └── nsp-frontend/SKILL.md        # Next.js 16 App Router, TypeScript DTOs, roster UI
├── backend/WorkforceRoster.Api/     # ASP.NET Core Web API + CP-SAT solver
│   ├── AGENTS.md                    # Backend-scoped rules
│   └── Dockerfile                   # Multi-stage .NET 10 Debian image (OR-Tools compatible)
└── frontend/workforce-roster-web/   # Next.js web application
    ├── AGENTS.md                    # Frontend-scoped & Next.js 16 rules
    └── Dockerfile                   # Multi-stage Node 22 standalone Next.js image
```

## Core Domain Rules (Non-Negotiable)
1. **Ward Management & Shift Composition (3 Shifts × 8h)**:
   - **Shift Hours**: `DAY` (`07:00–15:00`), `EVE` (`15:00–23:00`), `NGT` (`23:00–07:00`).
   - `HeadNurse` (`Head Nurse 01`, `IsAdmin = true`, `IsShiftEligible = false`): **1** person — **Management & Roster Admin only** (Mon–Fri, off Saturday & Sunday; does **not** enter shift rotation).
   - `RegisteredNurse` (`RN`): **8** persons per shift, stratified by experience tier (`TenPlusYears` 10+y Shift Lead / หัวหน้าเวร, `FiveToTenYears` 5–10y, `ThreeToFourYears` 3–4y, `ZeroToTwoYears` 0–2y):
     - At least **1** `10+y` RN per shift (tagged `IsShiftLead = true`)
     - At least **1** `5–10y` RN per shift
     - At most **3** `0–2y` Junior RNs per shift
   - `NursingAssistant` (`PN`/`NA`): **2** persons per shift.
   - **Exact Shift Coverage (Option A)**: Exact **8 RN + 2 NA** per shift (`10` staff/shift) with a `27 RN + 7 NA` ward pool (small relief buffer for approved leaves, fairly balanced total shifts per nurse).
   - **Strict 4-Pair Transition Allowlist (Option 2A) & Cross-Month Continuity**: Only `DAY -> NGT`, `DAY -> DAY`, `EVE -> DAY`, and `NGT -> EVE` are permitted; all other 5 pairs (`NGT -> DAY`, `DAY -> EVE`, `EVE -> EVE`, `EVE -> NGT`, `NGT -> NGT`) are forbidden unless overruled by `IsAdmin` with `OverruleReason`. Turnaround checks MUST span month boundaries (`StartDate - 1` → `StartDate` and `EndDate` → `EndDate + 1`, e.g., `31 Jan -> 1 Feb`) across CP-SAT solver, manual cell edits, and shift swaps.
   - **Per-Nurse Shift Balance**: Each nurse receives a balanced distribution of `DAY`, `EVE`, and `NGT` shifts across the month.
   - **Nurse Profile & HireDate-Driven Experience**: Every `Nurse` stores `Department`, `Position`, and `HireDate` (`DateOnly`); `YearsOfExperience` and `ExperienceTier` (`0–2y`, `3–4y`, `5–9y`, `10+y`) are always calculated from `HireDate` via `ExperienceCalculator`.
   - **Roster Period Selector, Excel Export & Yes/No Confirmation Dialogs**:
     - `/rosters/[periodId]` provides Year/Month combo boxes (`POST /api/v1/rosters/ensure`), showing `✓` only when `assignmentCount > 0`, and exports `.xlsx` via `ClosedXML` (`GET /api/v1/rosters/{periodId}/export` streamed through `/api/rosters/[periodId]/export`).
     - Destructive or privileged UI actions MUST use the shared `ConfirmDialog` (`Yes` / `No`): Clear & Auto-Schedule (Roster Matrix), Delete (Manage Nurses), Approve/Reject (Leaves), and Admin Force Overrule (Shift Swaps).
2. **Planning Horizon & Capacity Check**:
   - Head Nurse (`IsAdmin`) runs scheduling **1 month in advance** per `RosterPeriod`.
   - Before solving, the system calculates headcount capacity (minimum vs. recommended with leave buffer `%`) for `HeadNurse`, `RN Shift Lead (10+y)`, total `RN` (`8/shift`), and `NA` (`2/shift`).
3. **Leave Management**:
   - Supported types: `Sick`, `Personal`, `Vacation`, `Maternity`, `Emergency`.
   - Approved leaves are **hard constraints** (`assigned == 0`) during auto-scheduling and swap validation.
4. **Shift Swaps**:
   - **Same-role only**: `RN <-> RN`, `NA <-> NA`. Cross-role swaps and management-only `HeadNurse` swaps are always forbidden.
   - Block swaps that conflict with approved leaves, turnaround rest rules, or leave a shift without a `10+y` Shift Lead (`SHIFT_LEAD_MISSING`), returning structured `ValidationWarnings`.
5. **Admin Overrule & Auditability**:
   - Only `IsAdmin == true` (`HeadNurse`) may set `ForceOverrule = true` when staffing is short or a soft/turnaround rule must be bypassed.
   - Every overrule **MUST** record `OverruleReason` (non-empty), `OverruledByAdminId`, and `OverruledAt` (UTC).

## Engineering Rules
- **API Versioning & Security (`[ApiVersion]` + `[ApiKey]`)**:
  - All API controllers use URL + header API versioning (`Asp.Versioning.Mvc`, default `1.0`) with route convention `[Route("api/v{version:apiVersion}/<resource>")]` and `[ApiVersion("1.0")]`.
  - Protect controllers/endpoints with `[ApiKey]` (`ApiKeyFilter : IAuthorizationFilter` checking `x-functions-key` header against `ApiKeySettings:Keys` with expiration checks and 14-day rotation warning logs, following the `SimplifiedeCommerce.Api` pattern).
  - Never expose the API key in client-side Next.js bundles (`NEXT_PUBLIC_*`); all frontend-to-backend calls MUST go through `'use server'` Server Actions in `src/actions/<domain>.actions.ts` (following the `qnet-storefront/src/actions` pattern), attaching `x-functions-key` only on the server via `WORKFORCE_API_KEY`.
  - `[ApiKey]` secures API access at the client/app boundary; `IsAdmin` (`HeadNurse`) privileges (e.g. `ForceOverrule`, leave approval, capacity changes) must additionally be verified via authenticated user identity/authorization policy rather than trusting raw client flags.
- **Frontend Dependency Security (CVE Scanning)**:
  - Scan frontend npm dependencies against the OSV.dev vulnerability database using `scripts/scan-cve.mjs` (`node scripts/scan-cve.mjs` / `npm run scan:cve`) whenever adding or upgrading packages and before release; remediate findings via package updates or `package.json` `overrides`.
- **Scoped DB Access in Background Threads**: Never inject or capture EF Core `DbContext` directly inside a `BackgroundService` or background thread; always resolve a fresh scope via `IServiceScopeFactory`.
- **PostgreSQL Conventions**: Enforce `snake_case` naming via `.UseSnakeCaseNamingConvention()`. Use `DateOnly` for calendar shift dates, UTC `DateTime` for audit timestamps, `xmin` for optimistic concurrency on `ShiftAssignment`, and `jsonb` for configurable rule parameters.
- **API & DTO Consistency**: Keep backend DTOs and frontend `src/types/roster.ts` strictly synchronized. Never silently swallow `DbUpdateConcurrencyException` (return HTTP `409 Conflict`).
- **Next.js 16 Discipline**: Check `frontend/workforce-roster-web/node_modules/next/dist/docs/` before using framework APIs that may have breaking changes in Next.js 16 (e.g., async `params`/`searchParams`). Keep Server Components pure; isolate interactive matrices, modals, and form state in `'use client'` components.

- **Docker Desktop Deployment (`docker-compose.yml`)**:
  - Services: `postgres` (`postgres:17-alpine`, port `5432`), `backend` (`mcr.microsoft.com/dotnet/aspnet:10.0` Debian glibc — **do not** switch to Alpine because `Google.OrTools` native binaries require glibc; internal port `8080`, host `5175`), and `frontend` (`node:22-bookworm-slim` Next.js `output: "standalone"`, port `3000`).
  - Inside Docker network `workforce-net`, frontend Server Actions call `API_BASE_URL=http://backend:8080` with `WORKFORCE_API_KEY`; backend connects to `Host=postgres;Port=5432`.
  - Copy `.env.example` to `.env` and keep `.env` uncommitted.

## Skill Routing
Read the corresponding skill file before implementing or modifying modules in that area:
- **Backend / Database / API**: [`.agent/skills/nsp-backend/SKILL.md`](./.agent/skills/nsp-backend/SKILL.md)
- **CP-SAT Solver / Background Jobs**: [`.agent/skills/nsp-solver/SKILL.md`](./.agent/skills/nsp-solver/SKILL.md)
- **Frontend / Next.js UI**: [`.agent/skills/nsp-frontend/SKILL.md`](./.agent/skills/nsp-frontend/SKILL.md)

## Verification Commands
- **Backend build**: `dotnet build backend/WorkforceRoster.Api/WorkforceRoster.Api.csproj`
- **Frontend lint, build & CVE scan**: `npm --prefix frontend/workforce-roster-web run lint && npm --prefix frontend/workforce-roster-web run build && node frontend/workforce-roster-web/scripts/scan-cve.mjs`
- **Docker Desktop build & run**: `docker compose up --build -d` (validate config with `docker compose config`)
