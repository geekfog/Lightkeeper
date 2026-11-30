using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace Lightkeeper.Functions.Diagnostics;

/// <summary>Correlation ID accepted from callers, echoed in responses, and forwarded to downstream integrations.</summary>
public static partial class CorrelationId
{
    public const string HeaderName = "x-correlation-id";
    public const string LogScopeKey = "CorrelationId";

    /// <summary>Uses the caller's ID when it is safe to log and forward; otherwise the fallback (the Functions invocation ID).</summary>
    public static string Resolve(string? callerValue, string fallback) =>
        callerValue is not null && SafeValue().IsMatch(callerValue) ? callerValue : fallback;

    /// <summary>Resolves the request's correlation ID and echoes it in the response header.</summary>
    public static string Apply(HttpRequest request, string fallback)
    {
        var correlationId = Resolve(request.Headers[HeaderName], fallback);
        request.HttpContext.Response.Headers[HeaderName] = correlationId;
        return correlationId;
    }

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$")]
    private static partial Regex SafeValue();
}
