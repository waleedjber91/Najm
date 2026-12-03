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
    }
}
