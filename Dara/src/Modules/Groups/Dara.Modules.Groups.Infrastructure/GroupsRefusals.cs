using Dara.BuildingBlocks.Infrastructure.Refusals;
using Dara.Contracts.Errors;
using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Application.GroupMessages;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Domain.AgentOwners.Rules;
using Dara.Modules.Groups.Domain.AgentRuns.Rules;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Groups.Domain.MemberToolCalls.Rules;

namespace Dara.Modules.Groups.Infrastructure;

// the broken rules of the groups module with their own answer; the rules of format (name, endpoint, provider of the
// key, prompt, plan) stay rule_broken
public static class GroupsRefusals
{
    public static RefusalMap Add(RefusalMap map)
    {
        return map
            // also an expired code
            .Rule<ProvidedGroupJoiningCodeMustBeValidRule>(RefusalKind.Forbidden, GroupsErrorCodes.InvalidJoinCode)
            .Rule<GroupMemberCannotBeAddedTwiceRule>(RefusalKind.Conflict, GroupsErrorCodes.AlreadyMember)
            .Rule<RevokedMemberCannotJoinRule>(RefusalKind.Conflict, IdentityErrorCodes.ClientRevoked)
            .Rule<AuthorMustNotBeRevokedRule>(RefusalKind.Conflict, IdentityErrorCodes.ClientRevoked)
            .Rule<OwnerCannotLeaveNonEmptyGroupRule>(RefusalKind.Conflict, GroupsErrorCodes.OwnerCannotLeave)
            .Rule<OwnerCannotBeRemovedRule>(RefusalKind.Conflict, GroupsErrorCodes.OwnerCannotBeRemoved)
            .Rule<OnlyGroupOwnerCanManageGroupRule>(RefusalKind.Forbidden, CommonErrorCodes.Forbidden)
            .Rule<OnlyActualGroupMemberCanSendMessageRule>(RefusalKind.Forbidden, CommonErrorCodes.Forbidden)
            .Rule<OnlyAuthorCanDecideAboutPlanRule>(RefusalKind.Forbidden, CommonErrorCodes.Forbidden)
            .Rule<OnlyAuthorOrGroupOwnerCanCancelRunRule>(RefusalKind.Forbidden, CommonErrorCodes.Forbidden)
            // what the caller may not know about looks like an unknown resource
            .Rule<NonActualMemberCannotLeaveGroupRule>(RefusalKind.NotFound, CommonErrorCodes.NotFound)
            .Rule<OnlyExecutorCanAnswerToolCallRule>(RefusalKind.NotFound, CommonErrorCodes.NotFound)
            .Rule<PlanStepMustExistRule>(RefusalKind.NotFound, CommonErrorCodes.NotFound)
            .Rule<ApiKeyMustExistRule>(RefusalKind.NotFound, CommonErrorCodes.NotFound)
            .Rule<AgentConfigurationMustExistRule>(RefusalKind.NotFound, CommonErrorCodes.NotFound)
            .Rule<AgentConfigurationMustBelongToGroupOwnerRule>(RefusalKind.NotFound, CommonErrorCodes.NotFound)
            .Rule<AgentMustBeConfiguredRule>(RefusalKind.Conflict, GroupsErrorCodes.AgentNotConfigured)
            .Rule<AuthorMustNotHaveTooManyPlannedRunsRule>(RefusalKind.Conflict, GroupsErrorCodes.TooManyRunsPlanning)
            .Rule<AgentRunMustBeInStatusRule>(RefusalKind.Conflict, CommonErrorCodes.Conflict)
            .Rule<PlanMustHaveNoStepInProgressRule>(RefusalKind.Conflict, CommonErrorCodes.Conflict)
            .Rule<ToolCallMustBeWaitingRule>(RefusalKind.Conflict, GroupsErrorCodes.ToolCallNotAwaiting)
            .Rule<ExecutorMustBeInGroupRule>(RefusalKind.Conflict, GroupsErrorCodes.ToolCallNotAwaiting)
            .Rule<ToolCallResultMustNotBeTooLargeRule>(RefusalKind.Invalid, GroupsErrorCodes.InvalidToolCallResult)
            .Rule<ToolCallResultMustBeJsonRule>(RefusalKind.Invalid, GroupsErrorCodes.InvalidToolCallResult)
            .Rule<ToolCallReasonMustNotBeTooLongRule>(RefusalKind.Invalid, GroupsErrorCodes.InvalidToolCallResult)
            .Rule<ApiKeyInUseCannotBeRemovedRule>(RefusalKind.Conflict, GroupsErrorCodes.AgentApiKeyInUse)
            .Exception<UnknownMessageChannelException>(RefusalKind.Invalid, GroupsErrorCodes.InvalidChannel)
            .Exception<UnknownModelProviderException>(RefusalKind.Invalid, GroupsErrorCodes.UnknownModelProvider)
            .Exception<EndpointNotAcceptedException>(RefusalKind.Invalid, GroupsErrorCodes.EndpointNotAccepted)
            .Exception<ApiKeyRequiredException>(RefusalKind.Invalid, GroupsErrorCodes.ApiKeyRequired)
            // a client right after its registration, before groups know it; it tries again shortly, without Retry-After
            .Exception<MemberNotYetRegisteredException>(RefusalKind.Conflict, GroupsErrorCodes.MemberNotReady);
    }
}
