using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Dara.Api.Authentication;

// AnySession: the client token (jwt) or the cookie of the panel, both with the claim client; the default and the
// fallback policy, so every route without AllowAnonymous and the hub take both ways of signing in. Panel: only the
// cookie of a sign-in of the panel, for the routes that exist only for it (password, antiforgery token). The kind of
// a client is no policy: the rules of the modules check it
public static class AuthPolicies
{
    public const string AnySession = "AnySession";
    public const string Panel = "Panel";

    public static void Configure(AuthorizationOptions options)
    {
        var anySession = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme, AccountCookie.Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim(AuthClaims.Client)
            .Build();
        options.AddPolicy(AnySession, anySession);
        options.DefaultPolicy = anySession;
        options.FallbackPolicy = anySession;

        options.AddPolicy(Panel, policy => policy
            .AddAuthenticationSchemes(AccountCookie.Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim(AuthClaims.Scope, AuthClaims.ScopeAccount)
            .RequireClaim(AuthClaims.Client)
            .RequireClaim(AuthClaims.Session));
    }
}
