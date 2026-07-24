using Serilog.Context;

namespace Casework.Api.Auth;

/// <summary>
/// Assigns every request a correlation id (honouring an inbound <c>X-Correlation-Id</c>
/// header if present), echoes it on the response, pushes it into the Serilog context so it
/// tags every log line, and stores it for the audit trail.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(HeaderName, out var incoming) && !string.IsNullOrWhiteSpace(incoming)
            ? incoming.ToString()
            : Guid.NewGuid().ToString("N");

        context.Items[HeaderName] = correlationId;
        context.Response.Headers[HeaderName] = correlationId;

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }
}
