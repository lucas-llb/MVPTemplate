using Microsoft.Extensions.Options;

namespace MvpTemplate.Web.Configuration;

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public int PermitLimit { get; init; } = 100;

    public int WindowSeconds { get; init; } = 60;

    public int QueueLimit { get; init; } = 0;
}

public sealed class RateLimitingOptionsValidator : IValidateOptions<RateLimitingOptions>
{
    public ValidateOptionsResult Validate(string? name, RateLimitingOptions options)
    {
        var failures = new List<string>();

        if (options.PermitLimit <= 0)
        {
            failures.Add("RateLimiting:PermitLimit must be greater than zero.");
        }

        if (options.WindowSeconds <= 0)
        {
            failures.Add("RateLimiting:WindowSeconds must be greater than zero.");
        }

        if (options.QueueLimit < 0)
        {
            failures.Add("RateLimiting:QueueLimit must be zero or greater.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
