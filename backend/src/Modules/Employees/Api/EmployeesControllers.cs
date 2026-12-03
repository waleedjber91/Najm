using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Employees.Application;
using Najm.Modules.Employees.Domain;

namespace Najm.Modules.Employees.Api;

public sealed record CreateEmployeeBody(string? Mobile, string? EmployeeCode, string? FullName);

public sealed record UpdateEmployeeBody(string? EmployeeCode, string? FullName, bool IsActive = true);

public sealed record EmployeeResponse(Guid Id, Guid UserId, string EmployeeCode, string FullName, string Mobile, bool IsActive);

/// <summary>
/// Roster-change responses report booked jobs the change affected: <c>affectedReservations</c> no longer fit this
/// employee; of those, <c>reassigned</c> moved automatically to another employee and <c>needsAttention</c> are
/// flagged for an admin.
/// </summary>
public sealed record EmployeeUpdateResponse(EmployeeResponse Employee, int AffectedReservations, int Reassigned, int NeedsAttention);

public sealed record ShiftBody(DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? Notes);

public sealed record ShiftResponse(Guid Id, Guid EmployeeId, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? Notes);

public sealed record ShiftChangeResponse(ShiftResponse Shift, int AffectedReservations, int Reassigned, int NeedsAttention);

public sealed record UnavailabilityBody(DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? Reason);

public sealed record UnavailabilityResponse(Guid Id, Guid EmployeeId, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Reason);

public sealed record UnavailabilityChangeResponse(UnavailabilityResponse Unavailability, int AffectedReservations, int Reassigned, int NeedsAttention);

internal static class EmployeeMapping
{
    public static EmployeeResponse ToResponse(this Employee e) =>
        new(e.Id, e.UserId, e.EmployeeCode, e.FullName, e.MobileNumber, e.IsActive);

    public static ShiftResponse ToResponse(this EmployeeShift s, BusinessTime time) =>
        new(s.Id, s.EmployeeId, time.ToLocal(s.StartsAt), time.ToLocal(s.EndsAt), s.Notes);

    public static UnavailabilityResponse ToResponse(this EmployeeUnavailability u, BusinessTime time) =>
        new(u.Id, u.EmployeeId, time.ToLocal(u.StartsAt), time.ToLocal(u.EndsAt), u.Reason);
}

/// <summary>
/// Employee accounts. Creating an employee also creates their sign-in account: they sign in to the
/// Employee app with this mobile via WhatsApp OTP (<c>app: "Employee"</c>).
/// </summary>
[Route("api/v1/admin/employees")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Employees")]
public sealed class AdminEmployeesController(EmployeeAdminService employees) : ApiControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<EmployeeResponse>> List(CancellationToken ct) =>
        (await employees.ListAsync(ct)).Select(e => e.ToResponse());

    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmployeeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await employees.GetAsync(id, ct);
        return result.IsSuccess ? Ok(result.Value.ToResponse()) : Failure(result.Error);
    }

    [HttpPost]
    [ProducesResponseType<EmployeeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateEmployeeBody body, CancellationToken ct)
    {
        var result = await employees.CreateAsync(body.Mobile, new EmployeeInput(body.EmployeeCode, body.FullName), ct);
        return result.IsSuccess
            ? Created($"/api/v1/admin/employees/{result.Value.Id}", result.Value.ToResponse())
            : Failure(result.Error);
    }

    /// <summary>Set <c>isActive: false</c> to deactivate: the employee can no longer sign in or receive jobs.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<EmployeeUpdateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, UpdateEmployeeBody body, CancellationToken ct)
    {
        var result = await employees.UpdateAsync(id, new EmployeeInput(body.EmployeeCode, body.FullName, body.IsActive), ct);
        return result.IsSuccess
            ? Ok(new EmployeeUpdateResponse(result.Value.Item.ToResponse(), result.Value.Impact.Affected, result.Value.Impact.Reassigned, result.Value.Impact.NeedsAttention))
            : Failure(result.Error);
    }
}

/// <summary>
/// Individual shifts (no recurring templates). Send times with an offset, e.g. <c>2026-12-05T09:00:00+03:00</c>.
/// Responses use Amman local time.
/// </summary>
[Route("api/v1/admin/employees/{employeeId:guid}/shifts")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Employees")]
public sealed class AdminShiftsController(ShiftService shifts, BusinessTime time) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<IEnumerable<ShiftResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid employeeId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        var result = await shifts.ListShiftsAsync(employeeId, from, to, ct);
        return result.IsSuccess ? Ok(result.Value.Select(s => s.ToResponse(time))) : Failure(result.Error);
    }

    [HttpPost]
    [ProducesResponseType<ShiftResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(Guid employeeId, ShiftBody body, CancellationToken ct)
    {
        var result = await shifts.CreateShiftAsync(employeeId, new ShiftInput(body.StartsAt, body.EndsAt, body.Notes), ct);
        return result.IsSuccess
            ? Created($"/api/v1/admin/employees/{employeeId}/shifts/{result.Value.Id}", result.Value.ToResponse(time))
            : Failure(result.Error);
    }

    [HttpPut("{shiftId:guid}")]
    [ProducesResponseType<ShiftChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid employeeId, Guid shiftId, ShiftBody body, CancellationToken ct)
    {
        var result = await shifts.UpdateShiftAsync(employeeId, shiftId, new ShiftInput(body.StartsAt, body.EndsAt, body.Notes), ct);
        return result.IsSuccess
            ? Ok(new ShiftChangeResponse(result.Value.Item.ToResponse(time), result.Value.Impact.Affected, result.Value.Impact.Reassigned, result.Value.Impact.NeedsAttention))
            : Failure(result.Error);
    }

    /// <summary>Cancels the shift.</summary>
    [HttpDelete("{shiftId:guid}")]
    [ProducesResponseType<ShiftChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancel(Guid employeeId, Guid shiftId, CancellationToken ct)
    {
        var result = await shifts.CancelShiftAsync(employeeId, shiftId, ct);
        return result.IsSuccess
            ? Ok(new ShiftChangeResponse(result.Value.Item.ToResponse(time), result.Value.Impact.Affected, result.Value.Impact.Reassigned, result.Value.Impact.NeedsAttention))
            : Failure(result.Error);
    }
}

/// <summary>Periods an employee cannot work. They are excluded from new assignments immediately.</summary>
[Route("api/v1/admin/employees/{employeeId:guid}/unavailability")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Employees")]
public sealed class AdminUnavailabilityController(ShiftService shifts, BusinessTime time, ICurrentUser currentUser) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<IEnumerable<UnavailabilityResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid employeeId, CancellationToken ct)
    {
        var result = await shifts.ListUnavailabilityAsync(employeeId, ct);
        return result.IsSuccess ? Ok(result.Value.Select(u => u.ToResponse(time))) : Failure(result.Error);
    }

    [HttpPost]
    [ProducesResponseType<UnavailabilityChangeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(Guid employeeId, UnavailabilityBody body, CancellationToken ct)
    {
        var result = await shifts.CreateUnavailabilityAsync(
            employeeId, new UnavailabilityInput(body.StartsAt, body.EndsAt, body.Reason), currentUser.RequiredUserId, ct);
        return result.IsSuccess
            ? Created(
                $"/api/v1/admin/employees/{employeeId}/unavailability/{result.Value.Item.Id}",
                new UnavailabilityChangeResponse(result.Value.Item.ToResponse(time), result.Value.Impact.Affected, result.Value.Impact.Reassigned, result.Value.Impact.NeedsAttention))
            : Failure(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid employeeId, Guid id, CancellationToken ct)
    {
        var result = await shifts.RemoveUnavailabilityAsync(employeeId, id, ct);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }
}

/// <summary>The signed-in employee (Employee app).</summary>
[Route("api/v1/employee")]
[Authorize(Policy = Policies.Employee)]
[Tags("Employee")]
public sealed class EmployeeSelfController(NajmDbContext db, ShiftService shifts, BusinessTime time, ICurrentUser currentUser, TimeProvider clock)
    : ApiControllerBase
{
    [HttpGet("me")]
    [ProducesResponseType<EmployeeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var employee = await db.Set<Employee>().AsNoTracking().SingleOrDefaultAsync(e => e.UserId == currentUser.RequiredUserId, ct);
        return employee is null ? Failure(EmployeeErrors.NotFound) : Ok(employee.ToResponse());
    }

    /// <summary>Own shifts; defaults to now through the next 14 days.</summary>
    [HttpGet("shifts")]
    public async Task<IEnumerable<ShiftResponse>> Shifts(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        var start = from ?? clock.GetUtcNow();
        var end = to ?? start.AddDays(14);
        return (await shifts.ListOwnShiftsAsync(currentUser.RequiredUserId, start, end, ct)).Select(s => s.ToResponse(time));
    }
}
