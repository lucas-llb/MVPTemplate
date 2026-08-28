using Microsoft.EntityFrameworkCore;
using MvpTemplate.Infrastructure.Data;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace MvpTemplate.Web.Tests.Infrastructure;

public sealed class PostgreSqlRedisFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:15-alpine")
        .WithDatabase("mvptemplate_tests")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .WithCleanUp(true)
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine")
        .WithCleanUp(true)
        .Build();

    public string PostgresConnectionString => _postgres.GetConnectionString();

    public string RedisConnectionString => _redis.GetConnectionString();

    public string RedisInstanceName { get; } = $"MvpTemplate.Tests:{Guid.NewGuid():N}:";

    public Task StopPostgresAsync() => _postgres.StopAsync();

    public Task StartPostgresAsync() => _postgres.StartAsync();

    public Task StopRedisAsync() => _redis.StopAsync();

    public Task StartRedisAsync() => _redis.StartAsync();

    public async Task InitializeAsync()
    {
        try
        {
            await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(PostgresConnectionString)
                .Options;
            await using var db = new AppDbContext(options);
            await db.Database.MigrateAsync();
        }
        catch (Exception exception)
        {
            await DisposeAsync();
            throw new InvalidOperationException(
                "Integration tests require Docker with PostgreSQL and Redis available. " +
                "Start Docker Desktop and rerun the backend test suite.",
                exception);
        }
    }

    public async Task DisposeAsync()
    {
        await _redis.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgreSqlRedisCollection : ICollectionFixture<PostgreSqlRedisFixture>
{
    public const string Name = "PostgreSQL and Redis integration dependencies";
}
