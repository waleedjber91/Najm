using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Domain;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Customers.Application;
using Najm.Modules.Customers.Domain;

namespace Najm.Modules.Customers.Api;

// ---------- Addresses ----------

public sealed record AddressBody(
    string? Label,
    double Latitude,
    double Longitude,
    string? Street,
    string? BuildingNumber,
    string? Floor,
    string? Apartment,
    string? Landmark,
    string? AccessInstructions,
    string? GateCode,
    string? ParkingDetails,
    bool IsDefault = false);

public sealed record AddressResponse(
    Guid Id,
    string Label,
    double Latitude,
    double Longitude,
    string? Street,
    string? BuildingNumber,
    string? Floor,
    string? Apartment,
    string? Landmark,
    string? AccessInstructions,
    string? GateCode,
    string? ParkingDetails,
    bool IsDefault);

/// <summary>
/// The customer's saved addresses. PUT replaces all fields; <c>isDefault</c> is only used on create
/// (use POST /{id}/default to change the default). Check coverage with GET /api/v1/coverage/check.
/// </summary>
[Route("api/v1/me/addresses")]
[Authorize(Policy = Policies.Customer)]
[Tags("Me: Addresses")]
public sealed class MyAddressesController(AddressService addresses, ICurrentUser currentUser) : ApiControllerBase
{
    private Guid CustomerId => currentUser.RequiredUserId;

    [HttpGet]
    public async Task<IEnumerable<AddressResponse>> List(CancellationToken ct) =>
        (await addresses.ListAsync(CustomerId, ct)).Select(ToResponse);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AddressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Respond(await addresses.GetAsync(CustomerId, id, ct));

    [HttpPost]
    [ProducesResponseType<AddressResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(AddressBody body, CancellationToken ct) =>
        Respond(await addresses.CreateAsync(CustomerId, ToInput(body), body.IsDefault, ct), created: true);

    [HttpPut("{id:guid}")]
    [ProducesResponseType<AddressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, AddressBody body, CancellationToken ct) =>
        Respond(await addresses.UpdateAsync(CustomerId, id, ToInput(body), ct));

    [HttpPost("{id:guid}/default")]
    [ProducesResponseType<AddressResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MakeDefault(Guid id, CancellationToken ct) =>
        Respond(await addresses.SetDefaultAsync(CustomerId, id, ct));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        var result = await addresses.RemoveAsync(CustomerId, id, ct);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }

    private IActionResult Respond(Result<CustomerAddress> result, bool created = false)
    {
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var response = ToResponse(result.Value);
        return created ? Created($"/api/v1/me/addresses/{response.Id}", response) : Ok(response);
    }

    private static AddressInput ToInput(AddressBody b) => new(
        b.Label, b.Latitude, b.Longitude, b.Street, b.BuildingNumber, b.Floor, b.Apartment,
        b.Landmark, b.AccessInstructions, b.GateCode, b.ParkingDetails);

    internal static AddressResponse ToResponse(CustomerAddress a) => new(
        a.Id, a.Label, a.Latitude, a.Longitude, a.Street, a.BuildingNumber, a.Floor, a.Apartment,
        a.Landmark, a.AccessInstructions, a.GateCode, a.ParkingDetails, a.IsDefault);
}

// ---------- Vehicles ----------

public sealed record VehicleBody(
    Guid VehicleCategoryId,
    Guid MakeId,
    Guid ModelId,
    Guid ColorId,
    int Year,
    string? PlateNumber,
    bool IsDefault = false);

public sealed record NamedRef(Guid Id, string Name);

public sealed record VehicleResponse(
    Guid Id,
    NamedRef VehicleCategory,
    NamedRef Make,
    NamedRef Model,
    NamedRef Color,
    int Year,
    string PlateNumber,
    bool IsDefault);

/// <summary>
/// The customer's vehicles. Make/model/color/category ids come from /api/v1/catalog. Names in responses follow
/// Accept-Language. Plate numbers are normalized (Arabic digits → 0-9, separators → '-').
/// </summary>
[Route("api/v1/me/vehicles")]
[Authorize(Policy = Policies.Customer)]
[Tags("Me: Vehicles")]
public sealed class MyVehiclesController(VehicleService vehicles, ICurrentUser currentUser) : ApiControllerBase
{
    private Guid CustomerId => currentUser.RequiredUserId;

    [HttpGet]
    public async Task<IEnumerable<VehicleResponse>> List(CancellationToken ct) =>
        (await vehicles.ListAsync(CustomerId, ct)).Select(ToResponse);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Respond(await vehicles.GetAsync(CustomerId, id, ct));

    [HttpPost]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(VehicleBody body, CancellationToken ct) =>
        Respond(await vehicles.CreateAsync(CustomerId, ToInput(body), body.IsDefault, ct), created: true);

    [HttpPut("{id:guid}")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, VehicleBody body, CancellationToken ct) =>
        Respond(await vehicles.UpdateAsync(CustomerId, id, ToInput(body), ct));

    [HttpPost("{id:guid}/default")]
    [ProducesResponseType<VehicleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MakeDefault(Guid id, CancellationToken ct) =>
        Respond(await vehicles.SetDefaultAsync(CustomerId, id, ct));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        var result = await vehicles.RemoveAsync(CustomerId, id, ct);
        return result.IsSuccess ? NoContent() : Failure(result.Error);
    }

    private IActionResult Respond(Result<VehicleView> result, bool created = false)
    {
        if (!result.IsSuccess)
        {
            return Failure(result.Error);
        }

        var response = ToResponse(result.Value);
        return created ? Created($"/api/v1/me/vehicles/{response.Id}", response) : Ok(response);
    }

    private static VehicleInput ToInput(VehicleBody b) =>
        new(b.VehicleCategoryId, b.MakeId, b.ModelId, b.ColorId, b.Year, b.PlateNumber);

    internal static VehicleResponse ToResponse(VehicleView view)
    {
        var v = view.Vehicle;
        NamedRef Ref(Guid id) => new(id, view.Names.TryGetValue(id, out var name) ? name.Get(CultureInfo.CurrentUICulture) : string.Empty);
        return new VehicleResponse(v.Id, Ref(v.VehicleCategoryId), Ref(v.MakeId), Ref(v.ModelId), Ref(v.ColorId), v.Year, v.PlateNumber, v.IsDefault);
    }
}
