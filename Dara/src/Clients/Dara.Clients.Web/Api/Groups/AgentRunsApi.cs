using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;

namespace Dara.Clients.Web.Api.Groups;

// agent runs: pages of runs (of one group or of all groups of the acting client), one run with its plan, summary and
// tokens, and the decisions on it
public sealed class AgentRunsApi(PanelHttp http)
{
    // one page; NextCursor of the answer reads the older ones; actAs reads the runs of one client (its tool calls in the
    // control of a client), else of the acting client
    public Task<ApiResult<ListResponse<AgentRunSummaryResponse>>> GetPageAsync(Guid? groupId = null, string? cursor = null,
        int? limit = null, Guid? actAs = null, CancellationToken cancellation = default)
        => http.GetAsync<ListResponse<AgentRunSummaryResponse>>(AgentRunRoutes.AgentRuns(groupId, cursor, limit), cancellation, actAs);

    public Task<ApiResult<AgentRunResponse>> GetAsync(Guid agentRunId, Guid? actAs = null, CancellationToken cancellation = default)
        => http.GetAsync<AgentRunResponse>(AgentRunRoutes.AgentRun(agentRunId), cancellation, actAs);

    public Task<ApiResult> ApproveAsync(Guid agentRunId, CancellationToken cancellation = default)
        => http.PostAsync(AgentRunRoutes.Approve(agentRunId), null, cancellation);

    public Task<ApiResult> RejectAsync(Guid agentRunId, CancellationToken cancellation = default)
        => http.PostAsync(AgentRunRoutes.Reject(agentRunId), null, cancellation);

    public Task<ApiResult> CancelAsync(Guid agentRunId, CancellationToken cancellation = default)
        => http.PostAsync(AgentRunRoutes.Cancel(agentRunId), null, cancellation);
}
