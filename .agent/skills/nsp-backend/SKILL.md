---
name: nsp-backend
description: >-
  Use this skill when building or modifying C# .NET 10 Web API endpoints,
  EF Core PostgreSQL Code-First entities, migrations, DI services, or swap/leave/capacity
  business logic in backend/WorkforceRoster.Api.
---

# Backend & Database Skill (.NET 10 + EF Core PostgreSQL)

## When to Use
- Adding or editing domain entities/enums in `Domain/Entities/` or `Domain/Enums/`.
- Configuring `Data/NspDbContext.cs` or generating EF Core migrations.
- Implementing or updating `HeadcountCalculatorService`, `LeaveService`, `ShiftSwapService`, `RosterService`, or API controllers.
- Wiring DI, CORS, OpenAPI, or error handling in `Program.cs`.

## Target Project & Dependencies
- Project: `backend/WorkforceRoster.Api/WorkforceRoster.Api.csproj` (`net10.0`, `Nullable=enable`, `ImplicitUsings=enable`).
- Before writing `NspDbContext`, controllers, or versioning/security, ensure these NuGet packages are installed in the `.csproj`:
  - `Npgsql.EntityFrameworkCore.PostgreSQL`
  - `Microsoft.EntityFrameworkCore.Design`
  - `EFCore.NamingConventions`
  - `Asp.Versioning.Mvc`
  - `Asp.Versioning.Mvc.ApiExplorer`
  - `ClosedXML` (Roster Matrix `.xlsx` export)
- Recommended folder structure under `backend/WorkforceRoster.Api/`:
  - `Authorization/` — `ApiKeyAttribute.cs`, `ApiKeyFilter.cs`, `ApiKeySettings.cs`, `JwtSettings.cs`, `JwtTokenService.cs`.
  - `Domain/Enums/` — `NurseRole`, `ExperienceTier`, `LeaveType`, `LeaveStatus`, `SwapStatus`, `SolverJobStatus`, `PreferenceType`.
  - `Domain/Services/` — `ExperienceCalculator.cs` (derives `YearsOfExperience` and `ExperienceTier` from `Nurse.HireDate`).
  - `Domain/Entities/` — `Nurse` (with `Department`, `Position`, `HireDate`), `RosterPeriod`, `ShiftType`, `ShiftAssignment`, `LeaveRequest`, `ShiftSwapRequest`, `SolverJob`.
  - `Data/` — `NspDbContext.cs`, `DbSeeder.cs`, `Migrations/`.
  - `DTOs/` — Request/response records aligned with `frontend/workforce-roster-web/src/types/roster.ts`.
  - `Services/` — Domain services (`NurseService`, `HeadcountCalculatorService`, `LeaveService`, `ShiftSwapService`, `RosterService`, `RosterExcelExportService`).
  - `Controllers/` — Thin versioned REST controllers delegating all business logic to services.

## API Versioning & Security (`SimplifiedeCommerce.Api` Pattern)
- **Controller Attributes**: Every controller must declare API version, `[ApiKey]`, and versioned route:
  ```csharp
  [ApiVersion("1.0")]
  [ApiKey]
  [Route("api/v{version:apiVersion}/leaves")]
  [ApiController]
  public class LeavesController : ControllerBase
  ```
- **API Versioning Setup (`Program.cs`)**:
  - Configure `AddApiVersioning(...)` with `DefaultApiVersion = new ApiVersion(1, 0)`, `AssumeDefaultVersionWhenUnspecified = true`, `ReportApiVersions = true`, and `ApiVersionReader.Combine(new UrlSegmentApiVersionReader(), new HeaderApiVersionReader("X-Api-Version"))`.
  - Chain `.AddApiExplorer(o => { o.GroupNameFormat = "'v'VVV"; o.SubstituteApiVersionInUrl = true; })`.
- **API Key Authentication (`Authorization/`)**:
  - `ApiKeyAttribute`: `[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]` marker attribute.
  - `ApiKeySettings`: binds `ApiKeySettings:Keys` (`List<ApiKeyEntry>` with `Key`, `ExpiresAt`, `Description`) via `IOptions<ApiKeySettings>` (stored in User Secrets / environment variables / Key Vault, never committed).
  - `ApiKeyFilter : IAuthorizationFilter`: registered globally via `AddControllers(options => options.Filters.Add<ApiKeyFilter>())`.
    - Skips actions/controllers without `[ApiKey]` (e.g., `/healthz`).
    - Reads header `x-functions-key`; returns `401 Unauthorized` if missing, invalid, or `ExpiresAt <= DateTime.UtcNow`.
    - Prefer constant-time key comparison (`CryptographicOperations.FixedTimeEquals`) to avoid timing attacks.
    - Logs a warning when a valid key expires within 14 days to prompt rotation.
- **Role / Admin Authorization**:
  - `[ApiKey]` secures the API boundary; pair it with user authentication/authorization policies (e.g., `HeadNurseAdmin` policy checking authenticated `IsAdmin` / `HeadNurse` claim) for privileged operations (`ForceOverrule`, leave approval, `/capacity`, solver triggers).
- **CORS**: Allow the Next.js origin and explicitly permit `x-functions-key` and `X-Api-Version` headers when browser-to-API calls are used in development.

## Data Modeling & PostgreSQL Conventions
- **Naming**: Configure `.UseSnakeCaseNamingConvention()` in `AddDbContext<NspDbContext>(...)`.
- **Dates & Timestamps**:
  - Use `DateOnly` for calendar shift dates and leave date ranges.
  - Use `DateTime` (UTC, `DateTime.UtcNow`) for all audit timestamps (`CreatedAt`, `UpdatedAt`, `OverruledAt`).
- **Uniqueness**: Enforce a unique index on `ShiftAssignment (RosterPeriodId, NurseId, Date)`.
- **Optimistic Concurrency**: Map PostgreSQL system column `xmin` as row version on `ShiftAssignment` (`builder.Property(x => x.RowVersion).IsRowVersion()` or `UseXminAsConcurrencyToken()`).
- **Flexible Rules**: Store configurable shift requirements, turnaround pairs, and soft-constraint weights in PostgreSQL `jsonb` columns.
- **Audit Fields for Overrules**: Persist `IsOverruled`, `OverruleReason`, `OverruledByAdminId`, and `OverruledAt` on overruled assignments/swaps.

## Service & API Conventions
- Register all domain services as `Scoped` in `Program.cs`.
- **Nurse Management CRUD & Paging (`NurseService` / `NursesController`)**:
  - `GET /api/v1/nurses/search` supports keyword search, `department`/`role`/`experienceTier` filters, sorting, and server-side pagination (`PagedResultDto<NurseDto>`).
  - `POST/PUT /api/v1/nurses` (Admin only) automatically compute `YearsOfExperience` and `ExperienceTier` from `HireDate` via `ExperienceCalculator`.
  - `DELETE /api/v1/nurses/{id}` (Admin only) soft-deletes (`IsActive = false`) if shift/leave/swap history exists; otherwise hard-deletes.
- **Roster Period Lifecycle & Excel Export (`RosterService` / `RosterExcelExportService`)**:
  - `POST /api/v1/rosters/ensure` (Admin only) idempotently loads or creates a `RosterPeriod` for `(year, month)` and returns `AssignmentCount` so the UI knows whether a plan already exists.
  - `DELETE /api/v1/rosters/{periodId}/assignments?includeLocked={true|false}` (Admin only) clears existing assignments before re-scheduling.
  - `GET /api/v1/rosters/{periodId}/export` returns a formatted 2-sheet `.xlsx` workbook (`Roster Matrix` + `Summary`) built with `ClosedXML`.
  - Turnaround checks in `RosterService.UpsertAssignmentAsync` and `ShiftSwapService.ValidateSwapTargetAsync` MUST query adjacent dates across all periods (never filter adjacent-day queries by `RosterPeriodId`) so month boundaries (`31 Jan -> 1 Feb`) are enforced.
- **Leave Validation**: Approving a leave that overlaps an existing `ShiftAssignment` must flag the conflict or unassign according to workflow rules; approved leaves block future swaps and solver assignments.
- **Shift Swap Validation**:
  1. Reject cross-role swaps (`RN <-> NA`, `HeadNurse <-> RN`, etc.) unconditionally with HTTP `400`.
  2. Check approved leaves and turnaround rest rules for both nurses.
  3. If a non-admin swap violates constraints, return HTTP `400` with structured `ValidationWarnings` (`code`, `message`, `nurseId`, `date`).
  4. Allow override **only** when the caller has `IsAdmin == true`, sets `ForceOverrule == true`, and supplies a non-empty `OverruleReason`.
- **Concurrency Errors**: Catch `DbUpdateConcurrencyException` at controller/middleware level and return HTTP `409 Conflict` with a clear message so the UI can refresh.
- **CORS**: Configure a named CORS policy in `Program.cs` allowing the Next.js dev origin (`http://localhost:3000`).

## Implementation Workflow
1. Add/update entities and `IEntityTypeConfiguration<T>` classes.
2. Update `NspDbContext` and generate a migration:
   `dotnet ef migrations add <DescriptiveName> --project backend/WorkforceRoster.Api`
3. Implement service logic and register in `Program.cs` as `Scoped`.
4. Add/update thin controller endpoints and DTOs.
5. Build and verify:
   `dotnet build backend/WorkforceRoster.Api/WorkforceRoster.Api.csproj`
   *(Optional Docker check: `docker compose build backend` — Dockerfile must stay on Debian-based `mcr.microsoft.com/dotnet/aspnet:10.0` for `Google.OrTools` glibc compatibility and bind `ASPNETCORE_URLS=http://+:8080`.)*

## Anti-Patterns
- Do **NOT** swallow `DbUpdateConcurrencyException` silently.
- Do **NOT** allow cross-role shift swaps (`RN` swapping with `NA`), even with admin overrule.
- Do **NOT** hardcode connection strings or API keys inside `NspDbContext`, controllers, or committed `appsettings.json` files.
- Do **NOT** omit `[ApiVersion("1.0")]` or `[ApiKey]` on business endpoints (only health/diagnostics endpoints may omit `[ApiKey]`).
- Do **NOT** put business rules or EF queries directly inside controllers.
- Do **NOT** inject `NspDbContext` into singletons or `BackgroundService`.
