using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Dara.Modules.Identity.Domain.Users.Rules;

namespace Dara.Api.Modules.Identity;

// the broken rules of the identity module with their own answer; the rules of format and uniqueness (login, e-mail,
// password, name of a client) stay 400 rule_broken
public static class IdentityProblems
{
    public static ProblemMap Add(ProblemMap map)
    {
        return map
            .Rule<CurrentPasswordMustMatchRule>(StatusCodes.Status403Forbidden, IdentityErrorCodes.InvalidPassword)
            // a client of another account looks like an unknown one
            .Rule<ClientMustBelongToUserRule>(StatusCodes.Status404NotFound, IdentityErrorCodes.ClientNotFound)
            .Rule<ClientMustNotBeRevokedRule>(StatusCodes.Status409Conflict, IdentityErrorCodes.ClientRevoked)
            // also a login code for the main client
            .Rule<ClientMustNotBeMainRule>(StatusCodes.Status409Conflict, IdentityErrorCodes.MainClient);
    }
}
