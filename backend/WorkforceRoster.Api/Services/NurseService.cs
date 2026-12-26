using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Data;
using WorkforceRoster.Api.Domain.Entities;
using WorkforceRoster.Api.Domain.Enums;
using WorkforceRoster.Api.Domain.Services;
using WorkforceRoster.Api.DTOs;

namespace WorkforceRoster.Api.Services;

public interface INurseService
{
    Task<List<NurseDto>> GetAllActiveAsync(CancellationToken ct = default);
    Task<List<string>> GetDepartmentsAsync(CancellationToken ct = default);
    Task<PagedResultDto<NurseDto>> SearchPagedAsync(
        string? keyword,
        string? department,
        NurseRole? role,
        ExperienceTier? experienceTier,
        bool includeInactive = false,
        int page = 1,
        int pageSize = 10,
        string? sortBy = "employeeCode",
        string? sortDir = "asc",
        CancellationToken ct = default);
    Task<NurseDto> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<NurseDto> CreateAsync(CreateNurseRequestDto dto, CancellationToken ct = default);
    Task<NurseDto> UpdateAsync(Guid id, UpdateNurseRequestDto dto, CancellationToken ct = default);
    Task<(bool SoftDeleted, string Message)> DeleteAsync(Guid id, CancellationToken ct = default);
}

public sealed class NurseService : INurseService
{
    private readonly NspDbContext _db;

    public NurseService(NspDbContext db)
    {
        _db = db;
    }

    public async Task<List<NurseDto>> GetAllActiveAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var nurses = await _db.Nurses
            .AsNoTracking()
            .Where(n => n.IsActive)
            .OrderBy(n => n.Role)
            .ThenBy(n => n.HireDate)
            .ThenBy(n => n.EmployeeCode)
            .ToListAsync(ct);

        return nurses.Select(n => MapDto(n, today)).ToList();
    }

    public async Task<List<string>> GetDepartmentsAsync(CancellationToken ct = default)
    {
        return await _db.Nurses
            .AsNoTracking()
            .Select(n => n.Department)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(ct);
    }

    public async Task<PagedResultDto<NurseDto>> SearchPagedAsync(
        string? keyword,
        string? department,
        NurseRole? role,
        ExperienceTier? experienceTier,
        bool includeInactive = false,
        int page = 1,
        int pageSize = 10,
        string? sortBy = "employeeCode",
        string? sortDir = "asc",
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var query = _db.Nurses.AsNoTracking().AsQueryable();

        if (!includeInactive)
            query = query.Where(n => n.IsActive);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLowerInvariant();
            query = query.Where(n =>
                n.EmployeeCode.ToLower().Contains(kw) ||
                n.FullName.ToLower().Contains(kw) ||
                n.Email.ToLower().Contains(kw) ||
                n.Position.ToLower().Contains(kw) ||
                n.Department.ToLower().Contains(kw));
        }

        if (!string.IsNullOrWhiteSpace(department))
        {
            var dept = department.Trim();
            query = query.Where(n => n.Department == dept);
        }

        if (role.HasValue)
            query = query.Where(n => n.Role == role.Value);

        var allMatched = await query.ToListAsync(ct);

        // Always evaluate experience live from HireDate so ExperienceTier filter & sort are 100% accurate
        var evaluated = allMatched
            .Select(n => (Entity: n, Eval: ExperienceCalculator.Evaluate(n.HireDate, today)))
            .ToList();

        if (experienceTier.HasValue)
            evaluated = evaluated.Where(x => x.Eval.Tier == experienceTier.Value).ToList();

        var desc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);
        evaluated = (sortBy?.ToLowerInvariant()) switch
        {
            "fullname" => desc
                ? evaluated.OrderByDescending(x => x.Entity.FullName).ToList()
                : evaluated.OrderBy(x => x.Entity.FullName).ToList(),
            "department" => desc
                ? evaluated.OrderByDescending(x => x.Entity.Department).ThenBy(x => x.Entity.EmployeeCode).ToList()
                : evaluated.OrderBy(x => x.Entity.Department).ThenBy(x => x.Entity.EmployeeCode).ToList(),
            "position" => desc
                ? evaluated.OrderByDescending(x => x.Entity.Position).ThenBy(x => x.Entity.EmployeeCode).ToList()
                : evaluated.OrderBy(x => x.Entity.Position).ThenBy(x => x.Entity.EmployeeCode).ToList(),
            "role" => desc
                ? evaluated.OrderByDescending(x => x.Entity.Role).ThenBy(x => x.Entity.EmployeeCode).ToList()
                : evaluated.OrderBy(x => x.Entity.Role).ThenBy(x => x.Entity.EmployeeCode).ToList(),
            "hiredate" => desc
                ? evaluated.OrderByDescending(x => x.Entity.HireDate).ToList()
                : evaluated.OrderBy(x => x.Entity.HireDate).ToList(),
            "experience" or "yearsofexperience" => desc
                ? evaluated.OrderByDescending(x => x.Eval.Years).ThenBy(x => x.Entity.EmployeeCode).ToList()
                : evaluated.OrderBy(x => x.Eval.Years).ThenBy(x => x.Entity.EmployeeCode).ToList(),
            _ => desc
                ? evaluated.OrderByDescending(x => x.Entity.EmployeeCode).ToList()
                : evaluated.OrderBy(x => x.Entity.EmployeeCode).ToList(),
        };

        var totalItems = evaluated.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalItems / pageSize));
        var safePage = Math.Min(page, totalPages);

        var items = evaluated
            .Skip((safePage - 1) * pageSize)
            .Take(pageSize)
            .Select(x => MapDto(x.Entity, today))
            .ToList();

        return new PagedResultDto<NurseDto>(items, totalItems, safePage, pageSize, totalPages);
    }

    public async Task<NurseDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var nurse = await _db.Nurses.AsNoTracking().FirstOrDefaultAsync(n => n.Id == id, ct)
            ?? throw new DomainNotFoundException("Nurse not found.");

        return MapDto(nurse, DateOnly.FromDateTime(DateTime.UtcNow));
    }

    public async Task<NurseDto> CreateAsync(CreateNurseRequestDto dto, CancellationToken ct = default)
    {
        ValidateNurseFields(dto.EmployeeCode, dto.FullName, dto.Email, dto.Department, dto.Position, dto.HireDate);

        var code = dto.EmployeeCode.Trim().ToUpperInvariant();
        var email = dto.Email.Trim().ToLowerInvariant();

        if (await _db.Nurses.AnyAsync(n => n.EmployeeCode.ToUpper() == code, ct))
            throw new DomainValidationException($"Employee code '{code}' already exists.");

        if (await _db.Nurses.AnyAsync(n => n.Email.ToLower() == email, ct))
            throw new DomainValidationException($"Email '{email}' is already registered.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (years, tier) = ExperienceCalculator.Evaluate(dto.HireDate, today);

        var entity = new Nurse
        {
            EmployeeCode = code,
            FullName = dto.FullName.Trim(),
            Email = email,
            Department = dto.Department.Trim(),
            Position = dto.Position.Trim(),
            HireDate = dto.HireDate,
            Role = dto.Role,
            ExperienceTier = tier,
            YearsOfExperience = years,
            IsShiftEligible = dto.Role == NurseRole.HeadNurse ? false : dto.IsShiftEligible,
            IsAdmin = dto.Role == NurseRole.HeadNurse || dto.IsAdmin,
            TargetMonthlyHours = dto.TargetMonthlyHours > 0 ? dto.TargetMonthlyHours : 216,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var hasher = new PasswordHasher<Nurse>();
        var rawPassword = string.IsNullOrWhiteSpace(dto.Password) ? DbSeeder.DefaultDemoPassword : dto.Password;
        entity.PasswordHash = hasher.HashPassword(entity, rawPassword);

        _db.Nurses.Add(entity);
        await _db.SaveChangesAsync(ct);

        return MapDto(entity, today);
    }

    public async Task<NurseDto> UpdateAsync(Guid id, UpdateNurseRequestDto dto, CancellationToken ct = default)
    {
        ValidateNurseFields(dto.EmployeeCode, dto.FullName, dto.Email, dto.Department, dto.Position, dto.HireDate);

        var entity = await _db.Nurses.FirstOrDefaultAsync(n => n.Id == id, ct)
            ?? throw new DomainNotFoundException("Nurse not found.");

        var code = dto.EmployeeCode.Trim().ToUpperInvariant();
        var email = dto.Email.Trim().ToLowerInvariant();

        if (await _db.Nurses.AnyAsync(n => n.Id != id && n.EmployeeCode.ToUpper() == code, ct))
            throw new DomainValidationException($"Employee code '{code}' already exists.");

        if (await _db.Nurses.AnyAsync(n => n.Id != id && n.Email.ToLower() == email, ct))
            throw new DomainValidationException($"Email '{email}' is already registered.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (years, tier) = ExperienceCalculator.Evaluate(dto.HireDate, today);

        entity.EmployeeCode = code;
        entity.FullName = dto.FullName.Trim();
        entity.Email = email;
        entity.Department = dto.Department.Trim();
        entity.Position = dto.Position.Trim();
        entity.HireDate = dto.HireDate;
        entity.Role = dto.Role;
        entity.ExperienceTier = tier;
        entity.YearsOfExperience = years;
        entity.IsShiftEligible = dto.Role == NurseRole.HeadNurse ? false : dto.IsShiftEligible;
        entity.IsAdmin = dto.Role == NurseRole.HeadNurse || dto.IsAdmin;
        entity.TargetMonthlyHours = dto.TargetMonthlyHours > 0 ? dto.TargetMonthlyHours : entity.TargetMonthlyHours;
        entity.IsActive = dto.IsActive;

        if (!string.IsNullOrWhiteSpace(dto.Password))
        {
            var hasher = new PasswordHasher<Nurse>();
            entity.PasswordHash = hasher.HashPassword(entity, dto.Password);
        }

        await _db.SaveChangesAsync(ct);
        return MapDto(entity, today);
    }

    public async Task<(bool SoftDeleted, string Message)> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _db.Nurses.FirstOrDefaultAsync(n => n.Id == id, ct)
            ?? throw new DomainNotFoundException("Nurse not found.");

        var hasHistory =
            await _db.ShiftAssignments.AnyAsync(a => a.NurseId == id, ct) ||
            await _db.LeaveRequests.AnyAsync(l => l.NurseId == id, ct) ||
            await _db.ShiftSwapRequests.AnyAsync(s => s.RequesterNurseId == id || s.TargetNurseId == id, ct);

        if (hasHistory)
        {
            entity.IsActive = false;
            await _db.SaveChangesAsync(ct);
            return (true, $"Deactivated '{entity.FullName}' (soft delete) to preserve roster and audit history.");
        }

        _db.Nurses.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return (false, $"Deleted '{entity.FullName}' permanently.");
    }

    private static void ValidateNurseFields(
        string employeeCode,
        string fullName,
        string email,
        string department,
        string position,
        DateOnly hireDate)
    {
        if (string.IsNullOrWhiteSpace(employeeCode))
            throw new DomainValidationException("EmployeeCode is required.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainValidationException("FullName is required.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new DomainValidationException("A valid Email is required.");
        if (string.IsNullOrWhiteSpace(department))
            throw new DomainValidationException("Department is required.");
        if (string.IsNullOrWhiteSpace(position))
            throw new DomainValidationException("Position is required.");
        if (hireDate > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30))
            throw new DomainValidationException("HireDate cannot be more than 30 days in the future.");
    }

    public static NurseDto MapDto(Nurse n, DateOnly today)
    {
        var (years, tier) = ExperienceCalculator.Evaluate(n.HireDate, today);
        return new NurseDto(
            n.Id,
            n.EmployeeCode,
            n.FullName,
            n.Email,
            n.Department,
            n.Position,
            n.HireDate,
            n.Role.ToString(),
            tier.ToString(),
            years,
            n.IsShiftEligible,
            n.IsAdmin,
            n.TargetMonthlyHours,
            n.IsActive);
    }
}
