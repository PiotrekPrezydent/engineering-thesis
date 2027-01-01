namespace Dara.Api.Authentication;

// claims of the client token ("client", "signed_in_at", "scope") beside the standard "sub" (user id), "jti", "iat" and "exp", and of the cookie of the
// account panel ("sub", "client", "sid", "scope"); both ways of signing in give "sub" and "client", so the rest of the
// host and the modules do not know which way a request came. Only the host reads them, clients take their identity
// from AuthTokensResponse and GET /clients/me
public static class AuthClaims
{
    public const string Subject = "sub";
    public const string Scope = "scope";
    // the client id of a client token, and of the main client of the account in the panel cookie
    public const string Client = "client";
    // the id of the sign-in of the panel (PanelSignIn) in the panel cookie
    public const string Session = "sid";
    // the moment of the sign-in of a client token in ticks (utc); every refresh keeps it, a new login code gives a new one
    public const string SignedInAt = "signed_in_at";

    // a client token
    public const string ScopeClient = "client";
    // the panel cookie
    public const string ScopeAccount = "account";
}
