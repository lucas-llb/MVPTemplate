using Microsoft.Extensions.Options;

namespace MvpTemplate.Web.Configuration;

public sealed class TelemetryOptions
{
    public const string SectionName = "Telemetry";

    public bool Enabled { get; init; } = true;

    public string ServiceName { get; init; } = "MvpTemplate.Web";

    public string? OtlpEndpoint { get; init; }

    public double TraceSamplingRatio { get; init; } = 1.0;

    public bool MetricsEnabled { get; init; } = true;
}

public sealed class TelemetryOptionsValidator : IValidateOptions<TelemetryOptions>
{
    public ValidateOptionsResult Validate(string? name, TelemetryOptions options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.ServiceName))
        {
            failures.Add("Telemetry:ServiceName must not be empty.");
        }

        if (!double.IsFinite(options.TraceSamplingRatio)
            || options.TraceSamplingRatio is < 0.0 or > 1.0)
        {
            failures.Add("Telemetry:TraceSamplingRatio must be between 0.0 and 1.0.");
        }

        if (!string.IsNullOrWhiteSpace(options.OtlpEndpoint)
            && (!Uri.TryCreate(options.OtlpEndpoint, UriKind.Absolute, out var endpoint)
                || (endpoint.Scheme != Uri.UriSchemeHttp
                    && endpoint.Scheme != Uri.UriSchemeHttps)))
        {
            failures.Add("Telemetry:OtlpEndpoint must be an absolute HTTP or HTTPS URI.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
