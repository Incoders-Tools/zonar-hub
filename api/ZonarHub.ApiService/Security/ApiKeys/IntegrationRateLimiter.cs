using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace ZonarHub.ApiService.Security.ApiKeys;

/// <summary>
/// Per API key fixed-window limit of the integration API: <see cref="ApiSecurityOptions.IntegrationPermitLimit"/> calls
/// per <see cref="ApiSecurityOptions.WindowSeconds"/>, no queue. It runs after authentication (an endpoint filter), so
/// only authenticated keys consume permits and nobody can exhaust another organization's key by sending its prefix;
/// unauthenticated attempts fall under the global per-IP limit.
/// </summary>
internal sealed class IntegrationRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter;

    public IntegrationRateLimiter(IOptions<ApiSecurityOptions> options)
    {
        var security = options.Value;
        Window = TimeSpan.FromSeconds(security.WindowSeconds);
        _limiter = PartitionedRateLimiter.Create<string, string>(apiKeyId => RateLimitPartition.GetFixedWindowLimiter(
            apiKeyId,
            _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = security.IntegrationPermitLimit,
                QueueLimit = 0,
                Window = TimeSpan.FromSeconds(security.WindowSeconds),
            }));
    }

    /// <summary>Length of a window; the longest wait a rejected call can be told.</summary>
    public TimeSpan Window { get; }

    /// <summary>A permit for the key, or a lease that is not acquired when the key used its window.</summary>
    public RateLimitLease Acquire(string apiKeyId) => _limiter.AttemptAcquire(apiKeyId);

    public void Dispose() => _limiter.Dispose();
}

/// <summary>
/// Endpoint filter of the integration group: a key over its limit gets 429 <c>integrations.rate_limited</c> with
/// <c>Retry-After</c> (seconds) and the endpoint does not run.
/// </summary>
internal sealed class IntegrationRateLimitFilter(IntegrationRateLimiter limiter) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var apiKeyId = context.HttpContext.User.FindFirst(ApiKeyDefaults.ApiKeyIdClaim)?.Value;
        if (apiKeyId is null)
            return await next(context);

        using var lease = limiter.Acquire(apiKeyId);
        if (lease.IsAcquired)
            return await next(context);

        var retryAfter = lease.TryGetMetadata(MetadataName.RetryAfter, out var wait) ? wait : limiter.Window;
        context.HttpContext.Response.Headers.RetryAfter =
            Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

        return TypedResults.Problem(
            title: "Too many requests",
            detail: "integrations.errors.rate_limited",
            statusCode: StatusCodes.Status429TooManyRequests,
            extensions: new Dictionary<string, object?> { ["code"] = "integrations.rate_limited" });
    }
}
