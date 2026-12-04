using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Najm.BuildingBlocks.Application;
using Najm.BuildingBlocks.Infrastructure.Persistence;
using Najm.BuildingBlocks.Infrastructure.Storage;
using Najm.BuildingBlocks.Infrastructure.Time;
using Najm.BuildingBlocks.Infrastructure.Web;
using Najm.Modules.Catalog;
using Najm.Modules.Communications;
using Najm.Modules.Coverage;
using Najm.Modules.Customers;
using Najm.Modules.Employees;
using Najm.Modules.Identity;
using Najm.Modules.Administration;
using Najm.Modules.Bookings;
using Najm.Modules.Payments;
using Najm.Modules.Promotions;
using Najm.Modules.Scheduling;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

BusinessTime.AddBusinessTime(builder);
builder.AddNajmPersistence();
builder.AddNajmStorage();
builder.AddIdentityModule();
builder.AddCatalogModule();
builder.AddCoverageModule();
builder.AddCustomersModule();
builder.AddEmployeesModule();
builder.AddSchedulingModule();
builder.AddBookingsModule();
builder.AddPaymentsModule();
builder.AddCommunicationsModule();
builder.AddPromotionsModule();
builder.AddAdministrationModule();

builder.Services
    .AddControllers()
    .AddApplicationPart(typeof(IdentityModule).Assembly)
    .AddApplicationPart(typeof(CustomersModule).Assembly)
    .AddApplicationPart(typeof(CatalogModule).Assembly)
    .AddApplicationPart(typeof(CoverageModule).Assembly)
    .AddApplicationPart(typeof(EmployeesModule).Assembly)
    .AddApplicationPart(typeof(SchedulingModule).Assembly)
    .AddApplicationPart(typeof(BookingsModule).Assembly)
    .AddApplicationPart(typeof(PaymentsModule).Assembly)
    .AddApplicationPart(typeof(CommunicationsModule).Assembly)
    .AddApplicationPart(typeof(PromotionsModule).Assembly)
    .AddApplicationPart(typeof(AdministrationModule).Assembly)
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddRequestLocalization(options =>
{
    string[] cultures = ["en", "ar"];
    options.SetDefaultCulture("en").AddSupportedCultures(cultures).AddSupportedUICultures(cultures);
});

builder.Services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Najm API";
    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Access token from POST /api/v1/auth/otp/verify",
    };
    document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
    return Task.CompletedTask;
}));

builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString(PersistenceExtensions.ConnectionStringName)!, name: "postgres", tags: ["ready"]);

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<NajmDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseRequestLocalization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Najm API v1");
        options.RoutePrefix = "swagger";
    });
}
else
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

// Liveness: the process is up. Readiness: dependencies (PostgreSQL) are reachable.
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

app.MapControllers();
app.MapSignedFiles();

await app.RunAsync();

public partial class Program;
