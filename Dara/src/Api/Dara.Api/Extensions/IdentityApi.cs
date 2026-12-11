using System.Threading.RateLimiting;
using Dara.Api.Modules.Identity.Endpoints;

namespace Dara.Api.Extensions;

// what the host adds for the identity module: the rate limit of the client codes and its http endpoints
public static class IdentityApi
{
    // attempts of the client register and client login per client address in a fixed window of one minute
    public const string ClientCodeRateLimit = "client-code";

    public static WebApplicationBuilder AddIdentityApi(this WebApplicationBuilder builder)
    {
        AddClientCodeRateLimit(builder);
        return builder;
    }

    public static WebApplication MapIdentityApi(this WebApplication app)
    {
        app.MapAuthEndpoints();
        app.MapAccountEndpoints();
        app.MapClientEndpoints();
        app.MapUserEndpoints();
        return app;
    }

    // Auth:ClientCodePermitsPerMinute attempts, then 429
    private static void AddClientCodeRateLimit(WebApplicationBuilder builder)
    {
        var permits = builder.Configuration.GetValue("Auth:ClientCodePermitsPerMinute", 10);
        if (permits <= 0)
            throw new InvalidOperationException("Auth:ClientCodePermitsPerMinute must be positive");

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(ClientCodeRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permits,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
        });
    }
}
