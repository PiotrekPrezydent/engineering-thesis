using Dara.Modules.Identity.Domain.UserSessions;

namespace Dara.Modules.Identity.Application.Results;

// the result of a registration, a sign-in and a refresh of a client; a refusal is a result, not an exception, so the
// host maps it to a status code; the raw refresh token is only here. SignedInAt goes into the access token. EndedAt
// only when this refusal ended the session of the client (a refresh token used twice), for every copy of it
public record ClientTokensResult(
    AuthError? Error,
    Guid UserId,
    Guid ClientId,
    DateTime? SignedInAt,
    string? RefreshToken,
    DateTime? RefreshTokenExpiresAt,
    DateTime? EndedAt = null)
{
    public bool Succeeded => Error == null;

    public static ClientTokensResult Failed(AuthError error) =>
        new(error, Guid.Empty, Guid.Empty, null, null, null);

    public static ClientTokensResult Reused(UserSession session) =>
        new(AuthError.RefreshReused, session.UserId.Value, session.ClientId.Value, null, null, null, session.EndedAt);

    public static ClientTokensResult Issued(UserSession session, string refreshToken, DateTime refreshTokenExpiresAt) =>
        new(null, session.UserId.Value, session.ClientId.Value, session.SignedInAt, refreshToken, refreshTokenExpiresAt);
}
