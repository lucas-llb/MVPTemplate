using System.Text;
using System.Text.Json;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using MvpTemplate.Domain.Interfaces;
using MvpTemplate.Infrastructure.Caching;
using MvpTemplate.Infrastructure.Configuration;
using MvpTemplate.Infrastructure.Health;
using MvpTemplate.Web.Tests.Infrastructure;
using Xunit;

namespace MvpTemplate.Web.Tests;

public sealed class RedisOptionsTests
{
    [Fact]
    public void Defaults_AreDisabledOptionalAndHavePositiveTimeouts()
    {
        var options = new RedisOptions();

        options.Enabled.Should().BeFalse();
        options.Required.Should().BeFalse();
        options.InstanceName.Should().NotBeNullOrWhiteSpace();
        options.ConnectTimeoutMs.Should().BePositive();
        options.SyncTimeoutMs.Should().BePositive();
    }

    [Theory]
    [InlineData("", 1000, 1000, "Configuration")]
    [InlineData("localhost:6379", 0, 1000, "ConnectTimeoutMs")]
    [InlineData("localhost:6379", 1000, 0, "SyncTimeoutMs")]
    public void EnabledRedis_WithMissingOrInvalidValues_IsRejected(
        string configuration,
        int connectTimeoutMs,
        int syncTimeoutMs,
        string expectedMessage)
    {
        var options = new RedisOptions
        {
            Enabled = true,
            Configuration = configuration,
            ConnectTimeoutMs = connectTimeoutMs,
            SyncTimeoutMs = syncTimeoutMs
        };

        var result = new RedisOptionsValidator().Validate(Options.DefaultName, options);

        result.FailureMessage.Should().Contain(expectedMessage);
    }
}

public sealed class DisabledCacheServiceTests
{
    [Fact]
    public async Task DisabledCache_IsMissAndNoOpForEveryOperation()
    {
        ICacheService cache = new DisabledCacheService();

        (await cache.GetAsync<string>("key")).Should().BeNull();
        var set = () => cache.SetAsync("key", "value", TimeSpan.FromMinutes(1));
        var remove = () => cache.RemoveAsync("key");

        await set.Should().NotThrowAsync();
        await remove.Should().NotThrowAsync();
    }
}

public sealed class RedisCacheServiceTests
{
    [Fact]
    public async Task Cache_SerializesWithNamespaceAndRoundTripsValue()
    {
        var distributedCache = new MemoryDistributedCache();
        var cache = CreateCache(distributedCache, "app:");

        await cache.SetAsync("hello-message:v1", new HelloValue("Hello"), TimeSpan.FromMinutes(1));

        distributedCache.Values.Should().ContainKey("app:hello-message:v1");
        Encoding.UTF8.GetString(distributedCache.Values["app:hello-message:v1"]!)
            .Should().Contain("Hello");
        (await cache.GetAsync<HelloValue>("hello-message:v1"))!.Message.Should().Be("Hello");
    }

    [Fact]
    public async Task Cache_RemoveDeletesNamespacedValue()
    {
        var distributedCache = new MemoryDistributedCache();
        var cache = CreateCache(distributedCache, "app:");
        await cache.SetAsync("key", "value", TimeSpan.FromMinutes(1));

        await cache.RemoveAsync("key");

        (await cache.GetAsync<string>("key")).Should().BeNull();
    }

    [Fact]
    public async Task Cache_ExpiresValueAfterTtl()
    {
        var distributedCache = new MemoryDistributedCache();
        var cache = CreateCache(distributedCache, "app:");
        await cache.SetAsync("key", "value", TimeSpan.FromMilliseconds(10));

        await Task.Delay(50);

        (await cache.GetAsync<string>("key")).Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Cache_RejectsNonPositiveTtl(int seconds)
    {
        var cache = CreateCache(new MemoryDistributedCache(), "app:");

        var action = () => cache.SetAsync("key", "value", TimeSpan.FromSeconds(seconds));

        await action.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task Cache_ReadWriteAndRemoveFailuresFailOpen()
    {
        var cache = CreateCache(new ThrowingDistributedCache(), "app:");

        (await cache.GetAsync<string>("key")).Should().BeNull();
        await cache.SetAsync("key", "value", TimeSpan.FromMinutes(1));
        await cache.RemoveAsync("key");
    }

    private static RedisCacheService CreateCache(IDistributedCache distributedCache, string instanceName)
    {
        return new RedisCacheService(
            distributedCache,
            Options.Create(new RedisOptions { InstanceName = instanceName }),
            NullLogger<RedisCacheService>.Instance);
    }

    private sealed record HelloValue(string Message);
}

public sealed class HealthResponseWriterTests
{
    [Fact]
    public async Task Writer_ExposesAggregateStatusWithoutSensitiveDetails()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var report = new HealthReport(
            new Dictionary<string, HealthReportEntry>
            {
                ["redis"] = new HealthReportEntry(
                    HealthStatus.Unhealthy,
                    "redis unavailable",
                    TimeSpan.Zero,
                    new InvalidOperationException("Host=secret;Password=secret"),
                    new Dictionary<string, object>())
            },
            TimeSpan.FromMilliseconds(1));

        await HealthResponseWriter.WriteResponseAsync(context, report);

        context.Response.ContentType.Should().StartWith("application/json");
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        body.Should().Contain("Unhealthy");
        body.Should().NotContain("Password");
        body.Should().NotContain("Host=secret");
        body.Should().NotContain("redis unavailable");
    }
}

 [Collection(PostgreSqlRedisCollection.Name)]
public sealed class RedisHealthIntegrationTests(PostgreSqlRedisFixture fixture)
{
    [Fact]
    public async Task Live_RemainsHealthyWhenDatabaseAndRedisAreUnavailable()
    {
        using var factory = CreateFactory(redisEnabled: true, redisRequired: true, redisConfiguration: "localhost:1,abortConnect=false");
        using var client = factory.CreateClient();

        (await client.GetAsync("/health/live")).IsSuccessStatusCode.Should().BeTrue();
    }

    [Fact]
    public async Task RequiredUnavailableRedis_MakesReadyUnhealthyWithoutLeakingConfiguration()
    {
        using var factory = CreateFactory(redisEnabled: true, redisRequired: true, redisConfiguration: "localhost:1,abortConnect=false");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.ServiceUnavailable);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("localhost:1");
        body.Should().NotContain("Password");
    }

    [Fact]
    public async Task RequiredAvailableRedis_AllowsReady()
    {
        using var factory = CreateFactory(redisEnabled: true, redisRequired: true);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(
            System.Net.HttpStatusCode.OK,
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public Task DisabledRedis_UsesDisabledCacheWithoutConfiguration()
    {
        using var factory = CreateFactory(redisEnabled: false, redisRequired: false);

        factory.Services.GetRequiredService<ICacheService>()
            .Should().BeOfType<DisabledCacheService>();

        return Task.CompletedTask;
    }

    [Fact]
    public async Task OptionalUnavailableRedis_DoesNotBlockHelloResponse()
    {
        using var factory = CreateFactory(redisEnabled: true, redisRequired: false, redisConfiguration: "localhost:1,abortConnect=false");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/hello");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("message").GetString().Should().Be("Hello from Backend");
    }

    [Fact]
    public async Task OptionalUnavailableRedis_DoesNotBlockReadiness()
    {
        using var factory = CreateFactory(redisEnabled: true, redisRequired: false, redisConfiguration: "localhost:1,abortConnect=false");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("localhost:1");
    }

    private MvpTemplateWebApplicationFactory CreateFactory(
        bool redisEnabled,
        bool redisRequired,
        string? redisConfiguration = null)
        => new(fixture, settings =>
        {
            settings["Redis:Enabled"] = redisEnabled.ToString();
            settings["Redis:Required"] = redisRequired.ToString();
            settings["Redis:ConnectTimeoutMs"] = "100";
            settings["Redis:SyncTimeoutMs"] = "100";
            if (redisConfiguration is not null)
            {
                settings["Redis:Configuration"] = redisConfiguration;
            }
        });
}

internal sealed class MemoryDistributedCache : IDistributedCache
{
    private readonly Dictionary<string, (byte[] Value, DateTimeOffset? ExpiresAt)> _entries = new();

    public IReadOnlyDictionary<string, byte[]> Values =>
        _entries.ToDictionary(entry => entry.Key, entry => entry.Value.Value);

    public byte[]? Get(string? key)
    {
        if (key is null || !_entries.TryGetValue(key, out var entry))
        {
            return null;
        }

        if (entry.ExpiresAt is not null && entry.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            _entries.Remove(key);
            return null;
        }

        return entry.Value;
    }

    public Task<byte[]?> GetAsync(string? key, CancellationToken token = default)
        => Task.FromResult(Get(key));

    public void Set(string? key, byte[] value, DistributedCacheEntryOptions options)
    {
        if (key is not null)
        {
            _entries[key] = (value, GetExpiration(options));
        }
    }

    public Task SetAsync(string? key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
    {
        Set(key, value, options);
        return Task.CompletedTask;
    }

    public void Refresh(string? key) { }

    public Task RefreshAsync(string? key, CancellationToken token = default) => Task.CompletedTask;

    public void Remove(string? key)
    {
        if (key is not null)
        {
            _entries.Remove(key);
        }
    }

    public Task RemoveAsync(string? key, CancellationToken token = default)
    {
        Remove(key);
        return Task.CompletedTask;
    }

    private static DateTimeOffset? GetExpiration(DistributedCacheEntryOptions options)
    {
        if (options.AbsoluteExpirationRelativeToNow is { } relative)
        {
            return DateTimeOffset.UtcNow.Add(relative);
        }

        return options.AbsoluteExpiration;
    }
}

internal sealed class ThrowingDistributedCache : IDistributedCache
{
    public byte[]? Get(string? key) => throw new InvalidOperationException("cache failure");

    public Task<byte[]?> GetAsync(string? key, CancellationToken token = default)
        => Task.FromException<byte[]?>(new InvalidOperationException("cache failure"));

    public void Set(string? key, byte[] value, DistributedCacheEntryOptions options)
        => throw new InvalidOperationException("cache failure");

    public Task SetAsync(string? key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        => Task.FromException(new InvalidOperationException("cache failure"));

    public void Refresh(string? key) => throw new InvalidOperationException("cache failure");

    public Task RefreshAsync(string? key, CancellationToken token = default)
        => Task.FromException(new InvalidOperationException("cache failure"));

    public void Remove(string? key) => throw new InvalidOperationException("cache failure");

    public Task RemoveAsync(string? key, CancellationToken token = default)
        => Task.FromException(new InvalidOperationException("cache failure"));
}
