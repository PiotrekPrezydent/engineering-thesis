using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;

namespace Dara.Clients.Web.Api.Groups;

// tool calls, read only: the calls waiting for a client (X-Act-As of that client) and one call; the result and the
// rejection belong to the client that runs plugins, which the panel is not
public sealed class ToolCallsApi(PanelHttp http)
{
    public Task<ApiResult<List<AssignedToolCallResponse>>> GetAssignedAsync(Guid? actAs = null, CancellationToken cancellation = default)
        => http.GetListAsync<AssignedToolCallResponse>(ToolCallRoutes.Assigned, cancellation, actAs);

    public Task<ApiResult<ToolCallResponse>> GetAsync(Guid toolCallId, Guid? actAs = null, CancellationToken cancellation = default)
        => http.GetAsync<ToolCallResponse>(ToolCallRoutes.ToolCall(toolCallId), cancellation, actAs);
}
