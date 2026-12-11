using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Api.Modules.Authorization;

// the broken rules of the authorization module with their own answer; a caller who may not even read the object gets
// EntityNotFoundException from the module, the common 404
public static class AuthorizationProblems
{
    public static ProblemMap Add(ProblemMap map)
    {
        return map
            .Rule<GranterMustManageAccessRule>(StatusCodes.Status403Forbidden, CommonErrorCodes.Forbidden)
            // a relation without the permission grant_<resource>_<relation>
            .Rule<RelationMustBeGrantableRule>(StatusCodes.Status400BadRequest, AuthorizationErrorCodes.RelationNotGrantable)
            .Rule<RelationMustBeDeclaredRule>(StatusCodes.Status400BadRequest, AuthorizationErrorCodes.RelationNotDeclared)
            .Rule<RelationMustBeEstablishedRule>(StatusCodes.Status404NotFound, AuthorizationErrorCodes.RelationNotFound);
    }
}
