using System.Threading.RateLimiting;

namespace Dara.Api.Extensions;

// one way to limit attempts of a route: a named policy with a fixed window of one minute and the number of attempts
// from the section Auth of appsettings.json; more attempts get 429. The part of the host that owns the route adds its
// policy and puts RequireRateLimiting(policy) on the route
public static class RateLimitExtensions
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    // countedBy: who shares the attempts, e.g. ClientAddress or the acting account
    public static WebApplicationBuilder AddAttemptLimit(this WebApplicationBuilder builder, string policy, string permitsSetting,
        int defaultPermits, Func<HttpContext, string> countedBy)
    {
        var permits = builder.Configuration.GetValue(permitsSetting, defaultPermits);
        if (permits <= 0)
            throw new InvalidOperationException($"{permitsSetting} must be positive");

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
                countedBy(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permits,
                    Window = Window,
                    QueueLimit = 0
                }));
        });

        return builder;
    }

    // the address of the caller; behind a proxy of the section ForwardedHeaders the one the proxy gives
    public static string ClientAddress(HttpContext context)
    {
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
