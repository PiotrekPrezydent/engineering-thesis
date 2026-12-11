using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Modules.Identity.Application.Results;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Identity;

// a refused sign-in, registration, refresh or code: a result of the module, not an exception, so the endpoint answers
// with it itself
public static class AuthErrorProblems
{
    public static ProblemHttpResult ToProblem(this AuthError error)
    {
        return error switch
        {
            AuthError.InvalidCredentials => Unauthorized(IdentityErrorCodes.InvalidCredentials),
            AuthError.InvalidRegistrationCode => Unauthorized(IdentityErrorCodes.InvalidRegistrationCode),
            AuthError.InvalidLoginCode => Unauthorized(IdentityErrorCodes.InvalidLoginCode),
            AuthError.InvalidClientKind => ApiProblems.BadRequest(IdentityErrorCodes.InvalidClientKind),
            AuthError.ClientNotFound => ApiProblems.NotFound(IdentityErrorCodes.ClientNotFound),
            AuthError.ClientRevoked => ApiProblems.Conflict(IdentityErrorCodes.ClientRevoked),
            AuthError.RefreshInvalid => Unauthorized(IdentityErrorCodes.RefreshInvalid),
            AuthError.RefreshExpired => Unauthorized(IdentityErrorCodes.RefreshExpired),
            AuthError.RefreshReused => Unauthorized(IdentityErrorCodes.RefreshReused),
            AuthError.RefreshRevoked => Unauthorized(IdentityErrorCodes.RefreshRevoked),
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, "an auth error without a problem")
        };
    }

    private static ProblemHttpResult Unauthorized(string code)
    {
        return ApiProblems.Of(StatusCodes.Status401Unauthorized, code, null);
    }
}
