namespace Dara.Api.Authentication;

// a signed access token of a client and the moment it stops working
public record AccessToken(string Token, DateTime ExpiresAt);
