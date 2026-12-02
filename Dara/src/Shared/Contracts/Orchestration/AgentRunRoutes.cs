using Dara.Shared.Contracts.Auth;
using Dara.Shared.Contracts.Groups;

namespace Dara.Shared.Contracts.Orchestration;

// agent runs with the client token (only the author sees, decides and cancels its run), the result of a step with the
// token of the client the step went to, agent settings of a group with the cookie of the account panel of the owner
public static class AgentRunRoutes
{
    public const string AgentRuns = "/agent-runs";

    public static string AgentRun(Guid agentRunId) => $"{AgentRuns}/{agentRunId}";
    public static string Approve(Guid agentRunId) => $"{AgentRun(agentRunId)}/approve";
    public static string Reject(Guid agentRunId) => $"{AgentRun(agentRunId)}/reject";
    public static string Cancel(Guid agentRunId) => $"{AgentRun(agentRunId)}/cancel";

    // the panel acts as one client of its account (cookie): the runs that client authored
    public static string ClientAgentRuns(Guid clientId) => $"{AuthRoutes.AccountClientsGroup}/{clientId}/agent-runs";
    public static string ClientAgentRunsOfGroup(Guid clientId, Guid groupId) => $"{ClientAgentRuns(clientId)}?groupId={groupId}";
    public static string ClientAgentRun(Guid clientId, Guid agentRunId) => $"{ClientAgentRuns(clientId)}/{agentRunId}";
    public static string ClientApprove(Guid clientId, Guid agentRunId) => $"{ClientAgentRun(clientId, agentRunId)}/approve";
    public static string ClientReject(Guid clientId, Guid agentRunId) => $"{ClientAgentRun(clientId, agentRunId)}/reject";
    public static string ClientCancel(Guid clientId, Guid agentRunId) => $"{ClientAgentRun(clientId, agentRunId)}/cancel";

    public const string Steps = "/steps";

    public static string StepResult(Guid stepId) => $"{Steps}/{stepId}/result";

    public static string AgentSettings(Guid groupId) => $"{GroupRoutes.AccountGroups}/{groupId}/agent-settings";
    public static string PromptPrefix(Guid groupId) => $"{AgentSettings(groupId)}/prompt-prefix";
    public static string Provider(Guid groupId) => $"{AgentSettings(groupId)}/provider";
    public static string Model(Guid groupId) => $"{AgentSettings(groupId)}/model";
    public static string Endpoint(Guid groupId) => $"{AgentSettings(groupId)}/endpoint";
    public static string ApiKey(Guid groupId) => $"{AgentSettings(groupId)}/api-key";
}
