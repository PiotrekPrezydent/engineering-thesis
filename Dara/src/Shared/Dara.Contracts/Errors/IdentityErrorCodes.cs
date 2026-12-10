namespace Dara.Contracts.Errors;

// the "code" of a refused sign-in or a refused change of an account or a client
public static class IdentityErrorCodes
{
    // 401, an unknown login and a wrong password look the same
    public const string InvalidCredentials = "invalid_credentials";
    // 401, the registration code is unknown, used or expired: the panel creates a new one
    public const string InvalidRegistrationCode = "invalid_registration_code";
    // 401, the login code is unknown, replaced, used or expired: the panel issues a new one
    public const string InvalidLoginCode = "invalid_login_code";
    // 400, the kind of a new client is not one of ClientKinds
    public const string InvalidClientKind = "invalid_client_kind";
    // 403, the current password in a change of the account is wrong
    public const string InvalidPassword = "invalid_password";

    // 404, a missing client and a client the caller may not know about look the same
    public const string ClientNotFound = "client_not_found";
    // 409, a revoked client gets no code, takes no change and cannot sign in
    public const string ClientRevoked = "client_revoked";
    // 409, the main client of an account cannot be revoked
    public const string MainClient = "main_client";

    // 401, the refresh token gives no new access token: sign in with a new code from the panel
    public const string RefreshInvalid = "refresh_invalid";
    public const string RefreshExpired = "refresh_expired";
    public const string RefreshReused = "refresh_reused";
    public const string RefreshRevoked = "refresh_revoked";
}
