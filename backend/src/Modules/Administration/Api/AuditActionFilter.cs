using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Administration.Application;
using Najm.Modules.Administration.Domain;

namespace Najm.Modules.Administration.Api;

/// <summary>
/// Records every successful admin write (<c>POST/PUT/PATCH/DELETE /api/v1/admin/…</c>) in the audit log, in its own
/// database scope so it never mixes with the action's unit of work. Failed requests change nothing and are not recorded.
/// </summary>
public sealed partial class AuditActionFilter(
    IServiceScopeFactory scopes, ICurrentUser currentUser, TimeProvider clock, ILogger<AuditActionFilter> logger) : IAsyncActionFilter
{
    public const string AdminPrefix = "/api/v1/admin";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method) ||
            !request.Path.StartsWithSegments(AdminPrefix, StringComparison.OrdinalIgnoreCase) ||
            context.ActionDescriptor is not ControllerActionDescriptor action ||
            action.MethodInfo.IsDefined(typeof(NoAuditAttribute), true) ||
            action.ControllerTypeInfo.IsDefined(typeof(NoAuditAttribute), true))
        {
            await next();
            return;
        }

        // Capture before the action runs: it may change the bound objects.
        var arguments = context.ActionArguments
            .Where(a => a.Value is not CancellationToken)
            .ToDictionary(a => a.Key, a => a.Value);
        var (details, reason) = AuditSanitizer.Sanitize(arguments);

        var executed = await next();
        var status = executed.Result is IStatusCodeActionResult { StatusCode: { } code } ? code : StatusCodes.Status200OK;
        if (executed.Exception is not null && !executed.ExceptionHandled || status >= 400)
        {
            return;
        }

        var entity = action.ControllerName.StartsWith("Admin", StringComparison.Ordinal) && action.ControllerName.Length > 5
            ? action.ControllerName[5..]
            : action.ControllerName;
        var entry = AuditEvent.Create(
            clock.GetUtcNow(),
            currentUser.UserId,
            currentUser.MobileNumber,
            $"{entity}.{action.ActionName}",
            entity,
            EntityId(context, action, executed.Result),
            request.Method,
            request.Path.Value ?? "",
            status,
            reason,
            details,
            context.HttpContext.Connection.RemoteIpAddress?.ToString());

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<NajmDbContext>();
            db.Add(entry);
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The change itself succeeded; a missing audit entry must not turn it into an error for the admin.
            LogAuditFailed(logger, ex, entry.Action, entry.Path);
        }
    }

    /// <summary>The last id in the route (e.g. the shift in <c>employees/{employeeId}/attendance/{shiftId}</c>), else the created record's id.</summary>
    private static string? EntityId(ActionExecutingContext context, ControllerActionDescriptor action, object? result)
    {
        var fromRoute = action.Parameters
            .Where(p => p.BindingInfo?.BindingSource == BindingSource.Path || context.RouteData.Values.ContainsKey(p.Name))
            .Where(p => p.Name.EndsWith("id", StringComparison.OrdinalIgnoreCase))
            .Select(p => context.RouteData.Values.TryGetValue(p.Name, out var v) ? v?.ToString() : null)
            .LastOrDefault(v => v is not null);
        if (fromRoute is not null)
        {
            return fromRoute;
        }

        var value = (result as Microsoft.AspNetCore.Mvc.ObjectResult)?.Value;
        return value?.GetType().GetProperty("Id")?.GetValue(value)?.ToString();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not write the audit entry for {Action} ({Path})")]
    private static partial void LogAuditFailed(ILogger logger, Exception exception, string action, string path);
}
