using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

namespace Dara.Api.Modules.Groups;

// the broken rules of the groups module with their own answer; the rules of format (name, endpoint, provider of the
// key, prompt, plan) stay 400 rule_broken
public static class GroupsProblems
{
    public static ProblemMap Add(ProblemMap map)
    {
        return map
            // also an expired code
            .Rule<ProvidedGroupJoiningCodeMustBeValidRule>(StatusCodes.Status403Forbidden, GroupsErrorCodes.InvalidJoinCode)
            .Rule<GroupMemberCannotBeAddedTwiceRule>(StatusCodes.Status409Conflict, GroupsErrorCodes.AlreadyMember)
            .Rule<RevokedMemberCannotJoinRule>(StatusCodes.Status409Conflict, IdentityErrorCodes.ClientRevoked)
            .Rule<AuthorMustNotBeRevokedRule>(StatusCodes.Status409Conflict, IdentityErrorCodes.ClientRevoked)
            .Rule<OwnerCannotLeaveNonEmptyGroupRule>(StatusCodes.Status409Conflict, GroupsErrorCodes.OwnerCannotLeave)
            .Rule<OwnerCannotBeRemovedRule>(StatusCodes.Status409Conflict, GroupsErrorCodes.OwnerCannotBeRemoved)
            .Rule<OnlyGroupOwnerCanChooseAgentRule>(StatusCodes.Status403Forbidden, CommonErrorCodes.Forbidden)
            .Rule<OnlyActualGroupMemberCanSendMessageRule>(StatusCodes.Status403Forbidden, CommonErrorCodes.Forbidden)
            .Rule<AuthorMustBeGroupMemberRule>(StatusCodes.Status403Forbidden, CommonErrorCodes.Forbidden)
            .Rule<OnlyAuthorCanDecideAboutPlanRule>(StatusCodes.Status403Forbidden, CommonErrorCodes.Forbidden)
            .Rule<OnlyAuthorOrGroupOwnerCanCancelRunRule>(StatusCodes.Status403Forbidden, CommonErrorCodes.Forbidden)
            // what the caller may not know about looks like an unknown resource
            .Rule<NonActualMemberCannotLeaveGroupRule>(StatusCodes.Status404NotFound, CommonErrorCodes.NotFound)
            .Rule<OnlyExecutorCanAnswerToolCallRule>(StatusCodes.Status404NotFound, CommonErrorCodes.NotFound)
            .Rule<PlanStepMustExistRule>(StatusCodes.Status404NotFound, CommonErrorCodes.NotFound)
            .Rule<ApiKeyMustExistRule>(StatusCodes.Status404NotFound, CommonErrorCodes.NotFound)
            .Rule<AgentConfigurationMustExistRule>(StatusCodes.Status404NotFound, CommonErrorCodes.NotFound)
            .Rule<AgentConfigurationMustBelongToGroupOwnerRule>(StatusCodes.Status404NotFound, CommonErrorCodes.NotFound)
            .Rule<AgentMustBeConfiguredRule>(StatusCodes.Status409Conflict, GroupsErrorCodes.AgentNotConfigured)
            .Rule<AuthorMustNotHaveTooManyPlannedRunsRule>(StatusCodes.Status409Conflict, GroupsErrorCodes.TooManyRunsPlanning)
            .Rule<AgentRunMustBeInStatusRule>(StatusCodes.Status409Conflict, CommonErrorCodes.Conflict)
            .Rule<PlanMustHaveNoStepInProgressRule>(StatusCodes.Status409Conflict, CommonErrorCodes.Conflict)
            .Rule<ToolCallMustBeWaitingRule>(StatusCodes.Status409Conflict, GroupsErrorCodes.ToolCallNotAwaiting)
            .Rule<ExecutorMustBeInGroupRule>(StatusCodes.Status409Conflict, GroupsErrorCodes.ToolCallNotAwaiting)
            .Rule<ToolCallResultMustNotBeTooLargeRule>(StatusCodes.Status400BadRequest, GroupsErrorCodes.InvalidToolCallResult)
            .Rule<ToolCallResultMustBeJsonRule>(StatusCodes.Status400BadRequest, GroupsErrorCodes.InvalidToolCallResult)
            .Rule<ToolCallReasonMustNotBeTooLongRule>(StatusCodes.Status400BadRequest, GroupsErrorCodes.InvalidToolCallResult)
            .Rule<ApiKeyInUseCannotBeRemovedRule>(StatusCodes.Status409Conflict, GroupsErrorCodes.AgentApiKeyInUse)
            .Exception<UnknownModelProviderException>(StatusCodes.Status400BadRequest, GroupsErrorCodes.UnknownModelProvider)
            .Exception<EndpointNotAcceptedException>(StatusCodes.Status400BadRequest, GroupsErrorCodes.EndpointNotAccepted)
            // a client right after its registration, before groups know it; it tries again shortly, without Retry-After
            .Exception<MemberNotYetRegisteredException>(StatusCodes.Status409Conflict, GroupsErrorCodes.MemberNotReady);
    }
}
