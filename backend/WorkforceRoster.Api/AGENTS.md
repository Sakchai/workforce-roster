# Backend Rules — WorkforceRoster.Api

## Scope & Stack
- Applies to `backend/WorkforceRoster.Api` (`.NET 10.0`, ASP.NET Core Controllers, `Microsoft.AspNetCore.OpenApi`, `Google.OrTools` `9.15+`).
- Default dev URLs: `http://localhost:5175` and `https://localhost:7182`.
- Required packages (verify presence in `WorkforceRoster.Api.csproj` before adding persistence, versioning, or auth):
  - `Npgsql.EntityFrameworkCore.PostgreSQL`
  - `Microsoft.EntityFrameworkCore.Design`
  - `EFCore.NamingConventions`
  - `Asp.Versioning.Mvc`
  - `Asp.Versioning.Mvc.ApiExplorer`
  - `ClosedXML` (Roster Matrix `.xlsx` export)

## Mandatory Guidelines
- Read `../../.agent/skills/nsp-backend/SKILL.md` before changing entities, migrations, DI services, security filters, or controllers.
- Read `../../.agent/skills/nsp-solver/SKILL.md` before implementing or modifying CP-SAT constraints or solver background workers.
- Always calculate `YearsOfExperience` and `ExperienceTier` from `Nurse.HireDate` via `ExperienceCalculator.Evaluate(...)` rather than trusting stale stored values.
- Decorate all REST controllers with `[ApiVersion("1.0")]`, `[ApiKey]`, `[Route("api/v{version:apiVersion}/<resource>")]`, and `[ApiController]`.
- Register `ApiKeyFilter` globally in `AddControllers(options => options.Filters.Add<ApiKeyFilter>())` and bind `ApiKeySettings` from configuration (never hardcode API keys or connection strings in source code).
- Never resolve `NspDbContext` directly in `BackgroundService`; always create a scope via `IServiceScopeFactory`.
- Enforce the ward staffing composition (`Head Nurse 01` management-only Mon–Fri, `8 RN/shift` with `>=1` `10+y` Shift Lead / `>=1` `5–10y` / `<=3` `0–2y`, and `2 NA/shift` across `DAY 07:00-15:00`, `EVE 15:00-23:00`, `NGT 23:00-07:00`), strict 4-pair transitions including cross-month boundaries (`StartDate - 1` / `EndDate + 1`), same-role swaps, and audited `IsAdmin` overrules (`OverruleReason`, `OverruledByAdminId`, `OverruledAt`).

## Verification & Docker
- Containerization: [Dockerfile](./Dockerfile) uses `mcr.microsoft.com/dotnet/sdk:10.0` -> `mcr.microsoft.com/dotnet/aspnet:10.0` (Debian glibc required by `Google.OrTools`; **never** switch to Alpine musl) listening on `http://+:8080` as non-root `$APP_UID`.
- In `docker-compose.yml`, configuration is injected via `ConnectionStrings__DefaultConnection` (pointing to `Host=postgres`) and `ApiKeySettings__Keys__0__*` environment variables.
- Run `dotnet build` inside `backend/WorkforceRoster.Api` after any code change.
- Run `dotnet ef migrations add <MigrationName>` and verify generated migration SQL/code whenever entities or `NspDbContext` mappings change.
- Verify container image build with `docker compose build backend`.
