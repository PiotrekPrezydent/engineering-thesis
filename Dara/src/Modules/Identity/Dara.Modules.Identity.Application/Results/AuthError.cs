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
    // no client, or one of another account: the panel does not learn about clients of others
    ClientNotFound,
    ClientRevoked,
    RefreshInvalid,
    RefreshExpired,
    RefreshReused,
    RefreshRevoked
}
