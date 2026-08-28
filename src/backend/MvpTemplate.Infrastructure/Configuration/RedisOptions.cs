using Microsoft.Extensions.Options;

namespace MvpTemplate.Infrastructure.Configuration;

public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    public bool Enabled { get; init; }

    public bool Required { get; init; }

    public string? Configuration { get; init; }

    public string InstanceName { get; init; } = "MvpTemplate:";

    public int ConnectTimeoutMs { get; init; } = 5000;

    public int SyncTimeoutMs { get; init; } = 5000;
}

public sealed class RedisOptionsValidator : IValidateOptions<RedisOptions>
{
    public ValidateOptionsResult Validate(string? name, RedisOptions options)
    {
        var failures = new List<string>();

        if (options.Enabled && string.IsNullOrWhiteSpace(options.Configuration))
        {
            failures.Add("Redis:Configuration is required when Redis is enabled.");
        }

        if (options.ConnectTimeoutMs <= 0)
        {
            failures.Add("Redis:ConnectTimeoutMs must be greater than zero.");
        }

        if (options.SyncTimeoutMs <= 0)
        {
            failures.Add("Redis:SyncTimeoutMs must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(options.InstanceName))
        {
            failures.Add("Redis:InstanceName must not be empty.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
