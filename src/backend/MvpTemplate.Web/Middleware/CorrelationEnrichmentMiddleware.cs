using System.Diagnostics;
using Serilog.Context;

namespace MvpTemplate.Web.Middleware;

public sealed class CorrelationEnrichmentMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var activity = Activity.Current;
        if (activity is null)
        {
            await next(context);
            return;
        }

        var traceId = activity.TraceId.ToHexString();
        var spanId = activity.SpanId.ToHexString();

        context.Response.Headers["X-Trace-Id"] = traceId;

        using (LogContext.PushProperty("trace_id", traceId))
        using (LogContext.PushProperty("span_id", spanId))
        {
            await next(context);
        }
    }
}
