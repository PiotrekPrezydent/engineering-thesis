using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Domain.GroupMessages.Contents;

// the plan waits for the decision of the author of the prompt
public sealed record PlanProposed(AgentRunId AgentRunId) : MessageContent;
