using Dara.Server.Apps.API.Common.Errors;
using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.Rules;
using Dara.Server.Modules.Orchestration.Domain.Groups.Rules;

namespace Dara.Server.Apps.API.Modules.Orchestration;

// rules of orchestration that are no validation: the owner edits the settings, the author decides and cancels the plan
// (403), a decided or ended plan and a step that takes no answer any more (409); a step of another client looks like a
// missing step (404), so a client learns nothing about the steps of others
public static class OrchestrationProblems
{
    public static IResult? From(IBuisnessRule rule)
    {
        return rule switch
        {
            OnlyGroupOwnerCanChangeAgentSettingsRule or OnlyAuthorCanDecideAboutPlanRule or AuthorMustBeGroupParticipantRule => DomainProblems.Forbidden(rule),
            AgentRunMustBeInStatusRule or PlanStepMustBeWaitingForResultRule or PlanStepMustBeSentRule => DomainProblems.Conflict(rule),
            ResultMustComeFromStepParticipantRule or PlanStepMustExistRule => DomainProblems.NotFound("the step was not found"),
            _ => null
        };
    }
}
