using Dara.Api.Modules.Identity.Endpoints;
using Dara.Api.Modules.Identity.SignIn;

namespace Dara.Api.Extensions;

// what the host adds for the identity module: the rate limits of the client codes and of the password sign-in and its
// http endpoints
public static class IdentityApi
{
    // the client register and client login, anonymous routes, so attempts count per client address
    public const string ClientCodeRateLimit = "client-code";

    // the sign-in of the panel: attempts count per client address and login together. The login alone would let a stranger
    // lock an account, the address alone would lock everybody of one network
    public const string PasswordRateLimit = "password";

    public static WebApplicationBuilder AddIdentityApi(this WebApplicationBuilder builder)
    {
        builder.AddAttemptLimit(ClientCodeRateLimit, "Auth:ClientCodePermitsPerMinute", 10, RateLimitExtensions.ClientAddress);
        builder.AddAttemptLimit(PasswordRateLimit, "Auth:PasswordPermitsPerMinute", 10,
            context => $"{RateLimitExtensions.ClientAddress(context)} {context.Features.Get<AttemptedAccount>()!.Login}");
        return builder;
    }

    // before UseRateLimiter: the limit of the password sign-in needs the login from the body
    public static WebApplication UseAccountLogin(this WebApplication app)
    {
        app.UseMiddleware<AccountLoginMiddleware>();
        return app;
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
