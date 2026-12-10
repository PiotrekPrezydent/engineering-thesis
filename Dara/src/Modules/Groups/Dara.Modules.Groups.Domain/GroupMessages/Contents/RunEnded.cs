using Dara.Modules.Groups.Domain.AgentRuns;

namespace Dara.Modules.Groups.Domain.GroupMessages.Contents;

public sealed record RunEnded(AgentRunId AgentRunId) : MessageContent;
