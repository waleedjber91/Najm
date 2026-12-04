using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.Modules.Employees.Application;
using Najm.Modules.Employees.Contracts;
using Najm.Modules.Employees.Infrastructure;

namespace Najm.Modules.Employees;

public static class EmployeesModule
{
    /// <remarks>Requires an <see cref="IRosterChangeHandler"/> implementation (registered by the Bookings module).</remarks>
    public static IHostApplicationBuilder AddEmployeesModule(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IModuleModelConfiguration, EmployeesModelConfiguration>();
        builder.Services.AddScoped<EmployeeAdminService>();
        builder.Services.AddScoped<ShiftService>();
        builder.Services.AddScoped<AttendanceService>();
        builder.Services.AddScoped<IEmployeeRoster, EmployeeRoster>();
        builder.Services.AddScoped<IEmployeeDirectory, EmployeeDirectory>();
        return builder;
    }
}
