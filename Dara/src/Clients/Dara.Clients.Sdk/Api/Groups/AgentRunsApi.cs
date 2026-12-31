using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;

namespace Dara.Clients.Sdk.Api.Groups;

// the agent runs the caller may read; only the author decides about the plan, the owner of the group may also stop a run
public sealed class AgentRunsApi
{
    private readonly DaraHttpClient _http;

    internal AgentRunsApi(DaraHttpClient http)
    {
        _http = http;
    }

    public Task<ListResponse<AgentRunSummaryResponse>> ListAsync(Guid? groupId = null, string? cursor = null, int? limit = null,
        CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<AgentRunSummaryResponse>>(AgentRunRoutes.AgentRuns(groupId, cursor, limit),
            cancellationToken);
    }

    // null for a missing run and for a run the caller may not read
    public Task<AgentRunResponse?> GetAsync(Guid agentRunId, CancellationToken cancellationToken = default)
    {
        return _http.GetOrNullAsync<AgentRunResponse>(AgentRunRoutes.AgentRun(agentRunId), cancellationToken);
    }

    public Task ApproveAsync(Guid agentRunId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, AgentRunRoutes.Approve(agentRunId), null, cancellationToken);
    }

    public Task RejectAsync(Guid agentRunId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, AgentRunRoutes.Reject(agentRunId), null, cancellationToken);
    }

    // stops a run that has not ended: the device is told to stop its step, steps not sent yet never run
    public Task CancelAsync(Guid agentRunId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, AgentRunRoutes.Cancel(agentRunId), null, cancellationToken);
    }
}
