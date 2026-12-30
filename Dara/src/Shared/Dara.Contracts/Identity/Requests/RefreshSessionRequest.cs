namespace Dara.Contracts.Identity.Requests;

// a refresh token is used once, the answer has a new one
public record RefreshSessionRequest(string RefreshToken);
