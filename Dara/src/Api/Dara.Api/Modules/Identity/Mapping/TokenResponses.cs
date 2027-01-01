using Dara.Api.Authentication;
using Dara.Contracts.Identity.Responses;
using Dara.Modules.Identity.Application.Results;

namespace Dara.Api.Modules.Identity.Mapping;

// the same answer after a registration, a sign-in with a code and a refresh: the module gives the refresh token, the
// host signs the access token
public static class TokenResponses
{
    // only for a result that succeeded
    public static AuthTokensResponse ToResponse(this ClientTokensResult result, AccessTokenIssuer issuer)
    {
        var accessToken = issuer.IssueClient(result.UserId, result.ClientId, result.SignedInAt!.Value);

        return new AuthTokensResponse(
            accessToken.Token,
            accessToken.ExpiresAt,
            result.RefreshToken!,
            result.RefreshTokenExpiresAt!.Value,
            result.UserId,
            result.ClientId);
    }
}
