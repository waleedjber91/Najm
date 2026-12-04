using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Customers.Application;
using Najm.Modules.Customers.Contracts;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Customers.Api;

public sealed record CustomerStatusBody(string? Reason);

public sealed record CustomerSummaryResponse(Guid Id, string Mobile, string? FullName, bool IsActive, DateTimeOffset CreatedAt);

public sealed record CustomerDetailResponse(
    Guid Id,
    string Mobile,
    string? FullName,
    string PreferredLanguage,
    bool IsActive,
    DateTimeOffset CreatedAt,
    IReadOnlyList<VehicleResponse> Vehicles,
    IReadOnlyList<AddressResponse> Addresses);

/// <summary>Customer lookup for support and for booking on a customer's behalf, and blocking sign-in.</summary>
[Route("api/v1/admin/customers")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Customers")]
public sealed class AdminCustomersController(
    IUserDirectory users,
    ICustomerAssets customers,
    VehicleService vehicles,
    AddressService addresses,
    CustomerAccountService accounts) : ApiControllerBase
{
    private const int Limit = 50;

    /// <summary>Search by mobile digits or name; without <c>search</c>, the newest customers. At most 50 results.</summary>
    [HttpGet]
    public async Task<IEnumerable<CustomerSummaryResponse>> Search(string? search, CancellationToken ct)
    {
        // A name-only search must not fall back to "newest customers" on the mobile side.
        var hasDigits = search?.Any(char.IsDigit) ?? false;
        var byMobile = string.IsNullOrWhiteSpace(search) || hasDigits
            ? await users.SearchCustomersAsync(search, Limit, ct)
            : [];
        var found = byMobile.ToDictionary(u => u.UserId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var byName = await customers.FindByNameAsync(search, Limit, ct);
            foreach (var (id, user) in await users.GetAsync(byName.Where(id => !found.ContainsKey(id)).ToList(), ct))
            {
                if (user.Role == "Customer")
                {
                    found[id] = user;
                }
            }
        }

        var profiles = await customers.GetProfilesAsync(found.Keys.ToList(), ct);
        return found.Values
            .OrderByDescending(u => u.CreatedAt)
            .Take(Limit)
            .Select(u => new CustomerSummaryResponse(
                u.UserId, u.MobileNumber, profiles.TryGetValue(u.UserId, out var p) ? p.FullName : null, u.IsActive, u.CreatedAt));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CustomerDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var user = (await users.GetAsync([id], ct)).GetValueOrDefault(id);
        if (user is null || user.Role != "Customer")
        {
            return Failure(CustomerErrors.CustomerNotFound);
        }

        var profile = (await customers.GetProfilesAsync([id], ct)).GetValueOrDefault(id);
        return Ok(new CustomerDetailResponse(
            id,
            user.MobileNumber,
            profile?.FullName,
            profile?.PreferredLanguage ?? "ar",
            user.IsActive,
            user.CreatedAt,
            (await vehicles.ListAsync(id, ct)).Select(MyVehiclesController.ToResponse).ToList(),
            (await addresses.ListAsync(id, ct)).Select(MyAddressesController.ToResponse).ToList()));
    }

    /// <summary>
    /// Blocks the customer from signing in or refreshing a session (reason required; audited). Their open bookings
    /// are not changed: cancel them separately if needed.
    /// </summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(Guid id, CustomerStatusBody body, CancellationToken ct)
    {
        var result = await accounts.SetActiveAsync(id, false, body.Reason, ct);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }

    /// <summary>Lets a deactivated customer sign in again.</summary>
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(Guid id, CustomerStatusBody? body, CancellationToken ct)
    {
        var result = await accounts.SetActiveAsync(id, true, body?.Reason, ct);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }
}
