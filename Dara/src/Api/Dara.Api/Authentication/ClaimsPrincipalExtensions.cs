using System.Security.Claims;

namespace Dara.Api.Authentication;

// claims of a validated client token or of the panel cookie; MapInboundClaims is off, so the claims keep their jwt
// names; the client a request acts for is ActingClient, not these claims
public static class ClaimsPrincipalExtensions
{
    public static Guid UserId(this ClaimsPrincipal principal)
    {
        return RequiredGuid(principal, AuthClaims.Subject);
    }

    public static Guid ClientId(this ClaimsPrincipal principal)
    {
        return RequiredGuid(principal, AuthClaims.Client);
    }

    public static Guid PanelSignInId(this ClaimsPrincipal principal)
    {
        return RequiredGuid(principal, AuthClaims.Session);
    }

    // only in a client token
    public static DateTime SignedInAt(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirst(AuthClaims.SignedInAt)?.Value;
        if (!long.TryParse(value, out var ticks))
            throw new InvalidOperationException($"the session has no valid '{AuthClaims.SignedInAt}' claim");

        return new DateTime(ticks, DateTimeKind.Utc);
    }

    // the sign-in of the panel cookie, not a client token
    public static bool IsPanel(this ClaimsPrincipal principal)
    {
        return principal.HasClaim(AuthClaims.Scope, AuthClaims.ScopeAccount) && principal.HasClaim(c => c.Type == AuthClaims.Session);
    }

    private static Guid RequiredGuid(ClaimsPrincipal principal, string claimType)
    {
        var value = principal.FindFirst(claimType)?.Value;
        if (!Guid.TryParse(value, out var guid))
            throw new InvalidOperationException($"the session has no valid '{claimType}' claim");

        return guid;
    }
}
