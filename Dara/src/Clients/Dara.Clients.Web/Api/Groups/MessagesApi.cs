using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;

namespace Dara.Clients.Web.Api.Groups;

// the messages of one channel of a group (MessageChannels), newest first in pages; sending a message to the Agent
// channel starts an agent run (409 agent_not_configured, client_revoked)
public sealed class MessagesApi(PanelHttp http)
{
    // one page; NextCursor of the answer reads the older ones
    public Task<ApiResult<ListResponse<GroupMessageResponse>>> GetPageAsync(Guid groupId, string channel, string? cursor = null,
        int? limit = null, CancellationToken cancellation = default)
        => http.GetAsync<ListResponse<GroupMessageResponse>>(GroupRoutes.Messages(groupId, channel, cursor, limit), cancellation);

    public Task<ApiResult<SendGroupMessageResponse>> SendAsync(Guid groupId, string channel, string text, CancellationToken cancellation = default)
        => http.PostAsync<SendGroupMessageResponse>(GroupRoutes.Messages(groupId), new SendGroupMessageRequest(channel, text), cancellation);
}
