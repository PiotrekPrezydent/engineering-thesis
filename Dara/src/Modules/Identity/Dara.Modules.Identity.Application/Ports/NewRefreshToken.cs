namespace Dara.Modules.Identity.Application.Ports;

// the token goes to the client once, only the hash is stored
public record NewRefreshToken(string Token, string Hash);
