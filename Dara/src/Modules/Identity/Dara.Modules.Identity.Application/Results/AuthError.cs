namespace Dara.Modules.Identity.Application.Results;

public enum AuthError
{
    // an unknown login and a wrong password give the same error
    InvalidCredentials,
    // unknown, used or expired
    InvalidRegistrationCode,
    // unknown, replaced, used or expired
    InvalidLoginCode,
    // the kind of a new client is not PluginHost or Basic
    InvalidClientKind,
    RefreshInvalid,
    RefreshExpired,
    RefreshReused,
    RefreshRevoked
}
