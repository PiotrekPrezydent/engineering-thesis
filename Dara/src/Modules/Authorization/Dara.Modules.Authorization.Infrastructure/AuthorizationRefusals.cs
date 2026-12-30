using Dara.BuildingBlocks.Infrastructure.Refusals;
using Dara.Contracts.Errors;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Modules.Authorization.Infrastructure;

// the broken rules of the authorization module with their own answer; a caller who may not even read the object gets
// EntityNotFoundException from the module, the common not_found
public static class AuthorizationRefusals
{
    public static RefusalMap Add(RefusalMap map)
    {
        return map
            .Rule<GranterMustManageAccessRule>(RefusalKind.Forbidden, CommonErrorCodes.Forbidden)
            // a relation without the permission grant_<resource>_<relation>
            .Rule<RelationMustBeGrantableRule>(RefusalKind.Invalid, AuthorizationErrorCodes.RelationNotGrantable)
            .Rule<RelationMustBeDeclaredRule>(RefusalKind.Invalid, AuthorizationErrorCodes.RelationNotDeclared)
            .Rule<RelationMustBeEstablishedRule>(RefusalKind.NotFound, AuthorizationErrorCodes.RelationNotFound);
    }
}
