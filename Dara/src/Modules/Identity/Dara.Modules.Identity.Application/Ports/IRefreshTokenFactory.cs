namespace Dara.Modules.Identity.Application.Ports;

// a refresh token has 256 random bits, so a fast hash is enough to keep it out of the database
public interface IRefreshTokenFactory
{
    NewRefreshToken Create();

    string Hash(string refreshToken);
}
