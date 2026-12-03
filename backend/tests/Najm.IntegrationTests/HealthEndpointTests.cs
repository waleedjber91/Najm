using System.Net;
using Najm.IntegrationTests.Infrastructure;

namespace Najm.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public class HealthEndpointTests(NajmApiFactory factory)
{
    [Fact]
    public async Task Liveness_endpoint_returns_ok()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Readiness_endpoint_reports_database_healthy()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
