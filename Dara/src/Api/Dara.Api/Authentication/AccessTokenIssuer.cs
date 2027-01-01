using System.Globalization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dara.Api.Authentication;

// the host, not the identity module, issues access tokens: the token is a matter of transport, one key in one place
public class AccessTokenIssuer
{
    private readonly JwtOptions _options;
    private readonly SigningCredentials _credentials;
    private readonly TimeProvider _timeProvider;
    private readonly JsonWebTokenHandler _handler = new();

    public AccessTokenIssuer(JwtOptions options, TimeProvider timeProvider)
    {
        _options = options;
        _timeProvider = timeProvider;
        _credentials = new SigningCredentials(options.CreateSigningKey(), SecurityAlgorithms.HmacSha256);
    }

    // every client with a token gets one (PluginHost and Basic); the main client of the panel keeps its session in a cookie
    public AccessToken IssueClient(Guid userId, Guid clientId, DateTime signedInAt)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = now + _options.AccessTokenLifetime;

        var claims = new Dictionary<string, object>
        {
            [AuthClaims.Subject] = userId.ToString(),
            [AuthClaims.Scope] = AuthClaims.ScopeClient,
            [AuthClaims.Client] = clientId.ToString(),
            [AuthClaims.SignedInAt] = signedInAt.Ticks.ToString(CultureInfo.InvariantCulture),
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString()
        };

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            Claims = claims,
            SigningCredentials = _credentials
        });

        return new AccessToken(token, expiresAt);
    }
}
