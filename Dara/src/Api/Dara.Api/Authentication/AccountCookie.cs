using System.Security.Claims;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.UserSessions.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Dara.Api.Authentication;

// the session of the account panel: the cookie holds the id of a sign-in of the panel (PanelSignIn of the identity
// module), which the server checks on every request, so a sign-out ends it at once, and the id of the main client of
// the account, so the panel is an ordinary client for the rest of the system; the panel is served by this host (same site)
public static class AccountCookie
{
    public const string Scheme = "AccountCookie";
    public const string CookieName = "dara.account";

    // the cookie never outlives an unused sign-in: both get Modules:Identity:PanelSignInIdleLifetime, the cookie slides.
    // There is no absolute limit, a sign-in used all the time ends with a sign-out or a change of the password
    public static void Configure(CookieAuthenticationOptions options, TimeSpan idleLifetime)
    {
        options.Cookie.Name = CookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = idleLifetime;
        options.SlidingExpiration = true;

        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = ValidateAsync,
            // an api answers with a status code, there is no login page to redirect to
            OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            },
            OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
        };
    }

    public static ClaimsPrincipal CreatePrincipal(Guid userId, Guid mainClientId, Guid panelSignInId)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(AuthClaims.Subject, userId.ToString()),
            new Claim(AuthClaims.Client, mainClientId.ToString()),
            new Claim(AuthClaims.Session, panelSignInId.ToString()),
            new Claim(AuthClaims.Scope, AuthClaims.ScopeAccount)
        ], Scheme, AuthClaims.Subject, null);

        return new ClaimsPrincipal(identity);
    }

    // an ended, idle or unknown sign-in (or one of another account or main client) drops the cookie
    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        var userId = principal?.FindFirst(AuthClaims.Subject)?.Value;
        var mainClientId = principal?.FindFirst(AuthClaims.Client)?.Value;
        PanelSignInResult? valid = null;

        if (Guid.TryParse(principal?.FindFirst(AuthClaims.Session)?.Value, out var signInId))
        {
            var identity = context.HttpContext.RequestServices.GetRequiredService<IIdentityModule>();
            valid = await identity.AuthenticatePanelSignInAsync(signInId);
        }

        if (valid == null || valid.UserId.ToString() != userId || valid.MainClientId.ToString() != mainClientId)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(Scheme);
        }
    }
}
