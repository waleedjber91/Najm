using Microsoft.AspNetCore.Http;
using Najm.BuildingBlocks.Application;

namespace Najm.BuildingBlocks.Infrastructure.Web;

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public bool IsAuthenticated => accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid? UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(NajmClaims.Subject)?.Value, out var id) ? id : null;

    public string? MobileNumber => accessor.HttpContext?.User.FindFirst(NajmClaims.Mobile)?.Value;

    public Guid RequiredUserId =>
        UserId ?? throw new InvalidOperationException("The current request is not authenticated.");
}
