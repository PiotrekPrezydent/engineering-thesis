namespace Dara.Contracts.Identity.Responses;

// the tokens of a client after its registration, every sign-in and every refresh
public record AuthTokensResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    Guid UserId,
    Guid ClientId);
