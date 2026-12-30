using Dara.Api.Authorization;
using Dara.Api.Modules.Identity.Endpoints;
using Dara.Api.Modules.Identity.SignIn;

namespace Dara.Api.Extensions;

// what the host adds for the identity module: the rate limits of the client codes and of the passwords and its http
// endpoints
public static class IdentityApi
{
    // the client register and client login, anonymous routes, so attempts count per client address
    public const string ClientCodeRateLimit = "client-code";

    // the sign-in of the panel: attempts count per client address and login together. The login alone would let a stranger
    // lock an account, the address alone would lock everybody of one network. A second, higher limit counts the address
    // alone, so one address cannot try many logins: every attempt costs a password hash
    public const string PasswordRateLimit = "password";

    // the changes of the account that check the current password: attempts count per account, together for both routes, so
    // an open session of somebody else is no way to guess the password
    public const string CurrentPasswordRateLimit = "current-password";

    public static WebApplicationBuilder AddIdentityApi(this WebApplicationBuilder builder)
    {
        builder.AddAttemptLimit(ClientCodeRateLimit, "Auth:ClientCodePermitsPerMinute", 10, RateLimitExtensions.ClientAddress);
        builder.AddAttemptLimit(PasswordRateLimit, "Auth:PasswordPermitsPerMinute", 10,
            context => $"{RateLimitExtensions.ClientAddress(context)} {context.Features.Get<AttemptedAccount>()!.Login}");
        builder.AddSecondAttemptLimit(PasswordRateLimit, "Auth:PasswordPermitsPerMinuteOfAddress", 50, RateLimitExtensions.ClientAddress);
        builder.AddAttemptLimit(CurrentPasswordRateLimit, "Auth:CurrentPasswordPermitsPerMinute", 10,
            context => ActingClient.Of(context).UserId.ToString());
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
