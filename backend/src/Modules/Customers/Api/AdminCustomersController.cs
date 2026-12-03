using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Customers.Application;
using Najm.Modules.Customers.Contracts;
using Najm.Modules.Identity.Contracts;

namespace Najm.Modules.Customers.Api;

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

/// <summary>Read-only customer lookup for support and for booking on a customer's behalf.</summary>
[Route("api/v1/admin/customers")]
[Authorize(Policy = Policies.Admin)]
[Tags("Admin: Customers")]
public sealed class AdminCustomersController(
    IUserDirectory users,
    ICustomerAssets customers,
    VehicleService vehicles,
    AddressService addresses) : ApiControllerBase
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
}
