using Dara.BuildingBlocks.Domain.Events;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.AgentRuns.Events;

// the plan waits for the author, who reads its steps from the run
public record ExecutionPlanCreatedDomainEvent(AgentRunId AgentRunId, GroupId GroupId, MemberId AuthorId, ExecutionPlanId PlanId) : DomainEventBase;
