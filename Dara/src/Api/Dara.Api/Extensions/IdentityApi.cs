using Dara.Api.Modules.Identity.Endpoints;

namespace Dara.Api.Extensions;

// what the host adds for the identity module: the rate limit of the client codes and its http endpoints
public static class IdentityApi
{
    // the client register and client login, anonymous routes, so attempts count per client address
    public const string ClientCodeRateLimit = "client-code";

    public static WebApplicationBuilder AddIdentityApi(this WebApplicationBuilder builder)
    {
        builder.AddAttemptLimit(ClientCodeRateLimit, "Auth:ClientCodePermitsPerMinute", 10, RateLimitExtensions.ClientAddress);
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
}
