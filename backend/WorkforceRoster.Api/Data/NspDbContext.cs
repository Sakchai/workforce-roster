using Microsoft.EntityFrameworkCore;
using WorkforceRoster.Api.Domain.Entities;

namespace WorkforceRoster.Api.Data;

public sealed class NspDbContext : DbContext
{
    public NspDbContext(DbContextOptions<NspDbContext> options) : base(options)
    {
    }

    public DbSet<Nurse> Nurses => Set<Nurse>();
    public DbSet<ShiftType> ShiftTypes => Set<ShiftType>();
    public DbSet<RosterPeriod> RosterPeriods => Set<RosterPeriod>();
    public DbSet<ShiftAssignment> ShiftAssignments => Set<ShiftAssignment>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<ShiftSwapRequest> ShiftSwapRequests => Set<ShiftSwapRequest>();
    public DbSet<NursePreference> NursePreferences => Set<NursePreference>();
    public DbSet<SolverJob> SolverJobs => Set<SolverJob>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Nurse>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.EmployeeCode).IsUnique();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.ExperienceTier).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Department).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Position).HasMaxLength(100).IsRequired();
            entity.Property(x => x.EmployeeCode).HasMaxLength(32).IsRequired();
            entity.Property(x => x.FullName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(160).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        });

        modelBuilder.Entity<ShiftType>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ColorHex).HasMaxLength(16).IsRequired();
        });

        modelBuilder.Entity<RosterPeriod>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.Year, x.Month }).IsUnique();
            entity.Property(x => x.Name).HasMaxLength(128).IsRequired();
            entity.Property(x => x.RuleSetJson).HasColumnType("jsonb").IsRequired();
        });

        modelBuilder.Entity<ShiftAssignment>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.RosterPeriodId, x.NurseId, x.Date }).IsUnique();
            entity.Property(x => x.OverruleReason).HasMaxLength(500);
            entity.Property(x => x.RowVersion)
                .HasColumnName("xmin")
                .HasColumnType("xid")
                .ValueGeneratedOnAddOrUpdate()
                .IsConcurrencyToken();

            entity.HasOne(x => x.RosterPeriod)
                .WithMany(p => p.ShiftAssignments)
                .HasForeignKey(x => x.RosterPeriodId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Nurse)
                .WithMany(n => n.ShiftAssignments)
                .HasForeignKey(x => x.NurseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.ShiftType)
                .WithMany()
                .HasForeignKey(x => x.ShiftTypeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LeaveRequest>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.LeaveType).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Reason).HasMaxLength(500);

            entity.HasOne(x => x.Nurse)
                .WithMany(n => n.LeaveRequests)
                .HasForeignKey(x => x.NurseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShiftSwapRequest>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.OverruleReason).HasMaxLength(500);

            entity.HasOne(x => x.RosterPeriod)
                .WithMany()
                .HasForeignKey(x => x.RosterPeriodId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.RequesterNurse)
                .WithMany()
                .HasForeignKey(x => x.RequesterNurseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.TargetNurse)
                .WithMany()
                .HasForeignKey(x => x.TargetNurseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<NursePreference>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PreferenceType).HasConversion<string>().HasMaxLength(16);
            entity.HasIndex(x => new { x.RosterPeriodId, x.NurseId, x.Date, x.ShiftTypeId }).IsUnique();
        });

        modelBuilder.Entity<SolverJob>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.DeficitReportJson).HasColumnType("jsonb");
            entity.Property(x => x.SummaryMessage).HasMaxLength(1000);

            entity.HasOne(x => x.RosterPeriod)
                .WithMany(p => p.SolverJobs)
                .HasForeignKey(x => x.RosterPeriodId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
