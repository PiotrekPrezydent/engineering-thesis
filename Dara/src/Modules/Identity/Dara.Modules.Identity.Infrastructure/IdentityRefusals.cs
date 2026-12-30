using Dara.BuildingBlocks.Infrastructure.Refusals;
using Dara.Contracts.Errors;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Dara.Modules.Identity.Domain.Users.Rules;

namespace Dara.Modules.Identity.Infrastructure;

// the broken rules of the identity module with their own answer; the rules of format and uniqueness (login, e-mail,
// password, name of a client) stay rule_broken
public static class IdentityRefusals
{
    public static RefusalMap Add(RefusalMap map)
    {
        return map
            .Rule<CurrentPasswordMustMatchRule>(RefusalKind.Forbidden, IdentityErrorCodes.InvalidPassword)
            // a client of another account looks like an unknown one
            .Rule<ClientMustBelongToUserRule>(RefusalKind.NotFound, IdentityErrorCodes.ClientNotFound)
            .Rule<ClientMustNotBeRevokedRule>(RefusalKind.Conflict, IdentityErrorCodes.ClientRevoked)
            // also a login code for the main client
            .Rule<ClientMustNotBeMainRule>(RefusalKind.Conflict, IdentityErrorCodes.MainClient);
    }
}
