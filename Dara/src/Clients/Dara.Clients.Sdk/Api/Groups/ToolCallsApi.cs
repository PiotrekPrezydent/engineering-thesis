using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;

namespace Dara.Clients.Sdk.Api.Groups;

// tool calls: the client that runs a call reads it from its inbox and answers once, with a result or a rejection
public sealed class ToolCallsApi
{
    private readonly DaraHttpClient _http;

    internal ToolCallsApi(DaraHttpClient http)
    {
        _http = http;
    }

    // the calls that wait for this client, the oldest first
    public Task<ListResponse<AssignedToolCallResponse>> GetAssignedAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<AssignedToolCallResponse>>(ToolCallRoutes.Assigned, cancellationToken);
    }

    public Task<ToolCallResponse> GetAsync(Guid toolCallId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ToolCallResponse>(ToolCallRoutes.ToolCall(toolCallId), cancellationToken);
    }

    // the end of a call this client ran; the lengths are in ToolCallResultLimits
    public Task ReportResultAsync(Guid toolCallId, ReportToolCallResultRequest result, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, ToolCallRoutes.Result(toolCallId), result, cancellationToken);
    }

    // the client ran nothing, e.g. the method is unknown or disabled
    public Task RejectAsync(Guid toolCallId, string reason, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, ToolCallRoutes.Reject(toolCallId), new RejectToolCallRequest(reason), cancellationToken);
    }
}
