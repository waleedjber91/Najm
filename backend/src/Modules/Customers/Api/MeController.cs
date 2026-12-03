using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Customers.Application;
using Najm.Modules.Customers.Domain;

namespace Najm.Modules.Customers.Api;

public sealed record MeResponse(Guid Id, string? Mobile, string? FullName, string? Email, string PreferredLanguage);

/// <summary>Fields left out (null) are unchanged; an empty string clears <c>fullName</c> or <c>email</c>.</summary>
public sealed record UpdateMeBody(string? FullName, string? Email, string? PreferredLanguage);

/// <summary>The signed-in customer's own profile.</summary>
[Route("api/v1/me")]
[Authorize(Policy = Policies.Customer)]
[Tags("Me")]
public sealed class MeController(CustomerProfileService profiles, ICurrentUser currentUser) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<MeResponse>> Get(CancellationToken ct)
    {
        var profile = await profiles.GetOrCreateAsync(currentUser.RequiredUserId, ct);
        return ToResponse(profile);
    }

    [HttpPatch]
    [ProducesResponseType<MeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(UpdateMeBody body, CancellationToken ct)
    {
        var result = await profiles.UpdateAsync(
            currentUser.RequiredUserId,
            new UpdateProfileCommand(body.FullName, body.Email, body.PreferredLanguage),
            ct);
        return result.IsSuccess ? Ok(ToResponse(result.Value)) : Failure(result.Error);
    }

    private MeResponse ToResponse(CustomerProfile profile) =>
        new(profile.UserId, currentUser.MobileNumber, profile.FullName, profile.Email, profile.PreferredLanguage);
}
