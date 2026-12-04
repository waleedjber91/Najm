using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Employees.Domain;

namespace Najm.Modules.Employees.Infrastructure;

internal sealed class EmployeesModelConfiguration : IModuleModelConfiguration
{
    public const string Schema = "employees";

    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Employee>(employee =>
        {
            employee.ToTable("employees", Schema);
            employee.HasKey(e => e.Id);
            employee.Property(e => e.EmployeeCode).HasMaxLength(20);
            employee.Property(e => e.FullName).HasMaxLength(100);
            employee.Property(e => e.MobileNumber).HasMaxLength(20);
            employee.HasIndex(e => e.EmployeeCode).IsUnique();
            employee.HasIndex(e => e.UserId).IsUnique();
        });

        modelBuilder.Entity<EmployeeShift>(shift =>
        {
            shift.ToTable("employee_shifts", Schema);
            shift.HasKey(s => s.Id);
            shift.Property(s => s.Notes).HasMaxLength(500);
            shift.Ignore(s => s.Time);
            shift.HasIndex(s => new { s.EmployeeId, s.StartsAt });
            shift.HasOne<Employee>().WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EmployeeUnavailability>(period =>
        {
            period.ToTable("employee_unavailability", Schema);
            period.HasKey(u => u.Id);
            period.Property(u => u.Reason).HasMaxLength(200);
            period.Ignore(u => u.Time);
            period.HasIndex(u => new { u.EmployeeId, u.StartsAt });
            period.HasOne<Employee>().WithMany().HasForeignKey(u => u.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AttendanceRecord>(record =>
        {
            record.ToTable("attendance_records", Schema);
            record.HasKey(r => r.Id);
            record.Property(r => r.Id).ValueGeneratedNever();
            record.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            record.Property(r => r.Notes).HasMaxLength(AttendanceRecord.MaxNotes);
            record.Property(r => r.AdjustmentReason).HasMaxLength(AttendanceRecord.MaxReason);
            record.Property(r => r.Version).IsRowVersion();
            record.HasIndex(r => r.ShiftId).IsUnique();
            record.HasIndex(r => r.EmployeeId);
            record.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            record.HasOne<EmployeeShift>().WithMany().HasForeignKey(r => r.ShiftId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
