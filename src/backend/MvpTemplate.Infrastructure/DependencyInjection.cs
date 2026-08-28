using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using MvpTemplate.Domain.Interfaces;
using MvpTemplate.Infrastructure.Caching;
using MvpTemplate.Infrastructure.Configuration;
using MvpTemplate.Infrastructure.Data;
using MvpTemplate.Infrastructure.Health;

namespace MvpTemplate.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddSingleton<IValidateOptions<RedisOptions>, RedisOptionsValidator>();
        services.AddOptions<RedisOptions>()
            .BindConfiguration(RedisOptions.SectionName)
            .ValidateOnStart();

        var redisOptions = configuration
            .GetSection(RedisOptions.SectionName)
            .Get<RedisOptions>() ?? new RedisOptions();

        services.AddHealthChecks()
            .AddCheck<PostgreSqlHealthCheck>("postgresql", tags: ["ready"]);

        if (!redisOptions.Enabled)
        {
            services.AddSingleton<ICacheService, DisabledCacheService>();
            return services;
        }

        var configurationOptions = ConfigurationOptions.Parse(redisOptions.Configuration!);
        configurationOptions.AbortOnConnectFail = false;
        configurationOptions.ConnectTimeout = redisOptions.ConnectTimeoutMs;
        configurationOptions.AsyncTimeout = redisOptions.SyncTimeoutMs;
        configurationOptions.SyncTimeout = redisOptions.SyncTimeoutMs;

        services.AddSingleton<IConnectionMultiplexer>(_ =>
            ConnectionMultiplexer.Connect(configurationOptions));
        services.AddStackExchangeRedisCache(options =>
        {
            options.InstanceName = redisOptions.InstanceName;
        });
        services.AddOptions<RedisCacheOptions>()
            .Configure<IConnectionMultiplexer>((options, connection) =>
                options.ConnectionMultiplexerFactory = () =>
                    Task.FromResult(connection));
        services.AddSingleton<ICacheService, RedisCacheService>();

        if (redisOptions.Required)
        {
            services.AddHealthChecks()
                .AddCheck<RedisHealthCheck>("redis", tags: ["ready"]);
        }

        return services;
    }
}
