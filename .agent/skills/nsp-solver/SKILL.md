---
name: nsp-solver
description: >-
  Use this skill when implementing, debugging, or tuning the Google OR-Tools CP-SAT
  nurse scheduling solver, constraint model, infeasibility diagnostics, or async
  BackgroundService job execution in backend/WorkforceRoster.Api.
---

# OR-Tools CP-SAT Solver Skill

## When to Use
- Building or modifying the CP-SAT optimization model (`Google.OrTools.Sat`).
- Tuning hard/soft constraints, weights, or solver parameters (`max_time_in_seconds`, `num_search_workers`).
- Implementing asynchronous roster generation via `BackgroundService` and job status tracking.
- Generating pre-solve capacity checks or `INFEASIBLE` deficit reports.

## Decision Variables
- Model binary assignment variables `x[n, d, s] = model.NewBoolVar($"x_{n}_{d}_{s}")` where:
  - `n`: active nurse index (partitioned by `NurseRole`: `HeadNurse`, `RegisteredNurse`, `NursingAssistant`)
  - `d`: day index in the 1-month `RosterPeriod` (`DateOnly`)
  - `s`: working shift type index (e.g., `Day`/`Evening`/`Night` or `D12`/`N12`)

## Hard Constraints (Must Never Be Violated)
1. **Exact Shift Coverage & RN Skill-Mix (Option A)**: Exclude management-only staff (`IsShiftEligible == false`, i.e., `Head Nurse 01` who is Mon–Fri admin / Sat–Sun off). For every `(Date d, ShiftType s)` (`DAY 07:00-15:00`, `EVE 15:00-23:00`, `NGT 23:00-07:00`):
   - `Sum(x[n, d, s] for n in RN) == 8`
   - `Sum(x[n, d, s] for n in NA) == 2`
   - `Sum(x[n, d, s] for n in RN_TenPlusYears) >= 1` *(senior Shift Lead / หัวหน้าเวร, tagged `IsShiftLead = true`)*
   - `Sum(x[n, d, s] for n in RN_FiveToTenYears) >= 1`
   - `Sum(x[n, d, s] for n in RN_ZeroToTwoYears) <= 3`
   *(Read required counts from the period's `jsonb` `RuleSetJson`.)*
2. **At Most One Shift per Day**: `Sum_s x[n, d, s] <= 1` (with `27 RN + 7 NA` pool so approved leaves remain feasible and total working days are fairly balanced across each role).
3. **Approved Leaves**: For every approved `LeaveRequest` covering `(n, d)`, enforce `x[n, d, s] == 0` for all `s`.
4. **Admin-Locked Assignments**: For every existing `ShiftAssignment` with `IsLockedByAdmin == true` at `(n, d, s)`, enforce `x[n, d, s] == 1`.
5. **Strict 4-Pair Transition Allowlist (Option 2A) & Cross-Month Boundary Check**:
   - Only `DAY -> NGT`, `DAY -> DAY`, `EVE -> DAY`, and `NGT -> EVE` are permitted; forbid `NGT -> DAY`, `DAY -> EVE`, `EVE -> EVE`, `EVE -> NGT`, `NGT -> NGT` (`x[n, d, s_prev] + x[n, d + 1, s_next] <= 1`).
   - **Cross-Month Boundaries**: `RosterSolverBackgroundService` MUST load existing shifts from `period.StartDate.AddDays(-1)` (e.g. `31 Jan`) and `period.EndDate.AddDays(1)` (e.g. `1 Mar`) across all periods and pass them into `SolverInput` (`PreviousDayShiftByNurse`, `NextDayShiftByNurse`), forbidding illegal transitions on Day 0 and Last Day (`x[n, 0, s_next] == 0`, `x[n, lastDay, s_prev] == 0`).
   - Admin `ForceOverrule` with `OverruleReason` may bypass on manual edits/swaps.

## Soft Constraints (Weighted Objective Penalties)
Minimize a weighted sum of integer penalty variables (weights loaded from `jsonb` rule config):
- **Per-Nurse `DAY` / `EVE` / `NGT` Balance**: Minimize `max_s(count[n, s]) - min_s(count[n, s])` for each nurse `n`.
- **Daily Shift Size Balance**: Minimize `max_s(assigned[d, s]) - min_s(assigned[d, s])` across `DAY`/`EVE`/`NGT` each day.
- **Night Shift Fairness Across Same Role**: Minimize spread (`max - min`) of night shifts among nurses of the same role.
- **Nurse Preferences**: Reward `Prefer` and penalize `Avoid` shift/day requests.

## Asynchronous Execution Pattern
1. Enqueue a `SolverJob` (`RosterPeriodId`, `RequestedByAdminId`, `Status = Queued`) via a `Channel<Guid>` (singleton queue).
2. Consume jobs in a `BackgroundService` (`RosterSolverBackgroundService`).
3. Inside the worker loop, create a fresh DI scope per job using `IServiceScopeFactory` (`using var scope = _scopeFactory.CreateScope();`) to resolve `NspDbContext` and solver services.
4. Update job lifecycle transitions explicitly: `Queued` -> `Running` -> `Optimal` | `Feasible` | `Infeasible` | `Failed`.
5. Configure `CpSolver.StringParameters` with a bounded `max_time_in_seconds` (e.g., `30.0`–`60.0`) and `num_search_workers` appropriate for the host, and respect `CancellationToken`.
6. Persist resulting `ShiftAssignment` rows transactionally (preserving `IsLockedByAdmin` rows and avoiding overwrites of locked cells).

## Pre-Solve Check & Infeasibility Diagnostics
- Run a fast deterministic pre-check before invoking CP-SAT: for each `(Date, Role)`, compare available nurses (excluding approved leaves) against total daily role demand across all shifts.
- If pre-check fails or CP-SAT returns `CpSolverStatus.Infeasible`:
  - Return/persist a structured **Deficit Report** listing `(Date, ShiftType, Role, RequiredCount, AvailableCount, MissingCount)` and conflicting locked/leave causes.
  - Surface this report so the Head Nurse (`IsAdmin`) can adjust leaves, unlock conflicting cells, or apply an audited `ForceOverrule`.

## Verification
- Build check: `dotnet build backend/WorkforceRoster.Api/WorkforceRoster.Api.csproj`
- Docker runtime compatibility: `Google.OrTools` native libraries require **glibc** — always keep `backend/WorkforceRoster.Api/Dockerfile` on Debian-based `mcr.microsoft.com/dotnet/aspnet:10.0` (never Alpine/musl).
- Verify both a feasible 1-month 1-4-4 scenario (returns `Optimal` or `Feasible`, exact `1/4/4` coverage, zero leave/turnaround violations) and an intentionally understaffed scenario (returns `Infeasible` with an accurate deficit report).

## Anti-Patterns
- Do **NOT** run `CpSolver.Solve()` synchronously inside an HTTP controller action.
- Do **NOT** capture a scoped `NspDbContext` in a `BackgroundService` constructor.
- Do **NOT** return a generic `"Infeasible"` error without listing the specific `(Date, ShiftType, Role, MissingCount)` deficits.
- Do **NOT** overwrite `IsLockedByAdmin == true` assignments when saving solver output.
