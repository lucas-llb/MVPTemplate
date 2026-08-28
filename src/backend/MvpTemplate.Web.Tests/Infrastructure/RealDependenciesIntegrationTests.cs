using System.Net;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MvpTemplate.Infrastructure.Data;
using StackExchange.Redis;

namespace MvpTemplate.Web.Tests.Infrastructure;

[Collection(PostgreSqlRedisCollection.Name)]
public sealed class RealDependenciesIntegrationTests(PostgreSqlRedisFixture fixture)
{
    [Fact]
    public async Task Application_UsesMigratedPostgreSqlAndHealthyRedis()
    {
        using var factory = new MvpTemplateWebApplicationFactory(fixture);
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.GetConnectionString().Should().Be(fixture.PostgresConnectionString);

        var readiness = await client.GetAsync("/health/ready");
        var readinessBody = await readiness.Content.ReadAsStringAsync();

        readiness.StatusCode.Should().Be(HttpStatusCode.OK, readinessBody);
        db.Database.ProviderName.Should().Contain("Npgsql");
        (await db.Database.CanConnectAsync()).Should().BeTrue();
        var redis = scope.ServiceProvider.GetRequiredService<IConnectionMultiplexer>();
        (await redis.GetDatabase().PingAsync()).Should().BePositive();
        (await db.Database.GetAppliedMigrationsAsync()).Should().Contain("20260602202752_Initial");
    }

    [Fact]
    public async Task RequiredRedis_ReportsNotReadyWhileStoppedAndRecoversAfterRestart()
    {
        using (var factory = new MvpTemplateWebApplicationFactory(fixture))
        {
            using var client = factory.CreateClient();
            await fixture.StopRedisAsync();
            try
            {
                (await client.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
                (await client.GetAsync("/health/ready")).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            }
            finally
            {
                await fixture.StartRedisAsync();
            }
        }

        using var recoveredFactory = new MvpTemplateWebApplicationFactory(fixture);
        using var recoveredClient = recoveredFactory.CreateClient();
        await AssertReadyEventuallyAsync(recoveredClient);
    }

    [Fact]
    public async Task RequiredPostgreSql_ReportsNotReadyWhileStoppedAndRecoversAfterRestart()
    {
        using (var factory = new MvpTemplateWebApplicationFactory(fixture))
        {
            using var client = factory.CreateClient();
            await fixture.StopPostgresAsync();
            try
            {
                (await client.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
                (await client.GetAsync("/health/ready")).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            }
            finally
            {
                await fixture.StartPostgresAsync();
            }
        }

        using var recoveredFactory = new MvpTemplateWebApplicationFactory(fixture);
        using var recoveredClient = recoveredFactory.CreateClient();
        await AssertReadyEventuallyAsync(recoveredClient);
    }

    private static async Task AssertReadyEventuallyAsync(HttpClient client)
    {
        HttpStatusCode? statusCode = null;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            using var response = await client.GetAsync("/health/ready");
            statusCode = response.StatusCode;
            if (response.StatusCode == HttpStatusCode.OK)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        statusCode.Should().Be(HttpStatusCode.OK);
    }
}
