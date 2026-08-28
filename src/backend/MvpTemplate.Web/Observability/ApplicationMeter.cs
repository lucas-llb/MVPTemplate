using System.Diagnostics.Metrics;

namespace MvpTemplate.Web.Observability;

public static class ApplicationMeter
{
    public const string Name = "MvpTemplate.Web";

    public static readonly Meter Meter = new(Name);
}
