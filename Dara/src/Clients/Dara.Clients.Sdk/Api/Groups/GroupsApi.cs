using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;

namespace Dara.Clients.Sdk.Api.Groups;

// the groups of the caller, their members, messages and chosen agent; a client registered a moment ago may get
// member_not_ready, which the SDK tries again
public sealed class GroupsApi
{
    private readonly DaraHttpClient _http;

    internal GroupsApi(DaraHttpClient http)
    {
        _http = http;
    }

    public Task<ListResponse<GroupSummaryResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<GroupSummaryResponse>>(GroupRoutes.Groups, cancellationToken);
    }

    // the caller becomes the owner and the first member
    public Task<CreateGroupResponse> CreateAsync(string name, CancellationToken cancellationToken = default)
    {
        return _http.SendForAsync<CreateGroupResponse>(HttpMethod.Post, GroupRoutes.Groups, new CreateGroupRequest(name),
            cancellationToken);
    }

    public Task<GroupResponse> GetAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<GroupResponse>(GroupRoutes.Group(groupId), cancellationToken);
    }

    public Task RenameAsync(Guid groupId, string name, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Patch, GroupRoutes.Group(groupId), new RenameGroupRequest(name), cancellationToken);
    }

    public Task DeleteAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Delete, GroupRoutes.Group(groupId), null, cancellationToken);
    }

    public Task JoinAsync(Guid groupId, string joinCode, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, GroupRoutes.Join(groupId), new JoinGroupRequest(joinCode), cancellationToken);
    }

    public Task LeaveAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, GroupRoutes.Leave(groupId), null, cancellationToken);
    }

    public Task RemoveMemberAsync(Guid groupId, Guid memberId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Delete, GroupRoutes.Member(groupId, memberId), null, cancellationToken);
    }

    // the new code replaces the old one at once, without a date it does not expire
    public Task<JoinCodeResponse> RegenerateJoinCodeAsync(Guid groupId, DateTime? expiresAt = null,
        CancellationToken cancellationToken = default)
    {
        return _http.SendForAsync<JoinCodeResponse>(HttpMethod.Post, GroupRoutes.JoinCode(groupId),
            new RegenerateJoinCodeRequest(expiresAt), cancellationToken);
    }

    // one channel of MessageChannels from the newest message; NextCursor reads the older page
    public Task<ListResponse<GroupMessageResponse>> GetMessagesAsync(Guid groupId, string? channel = null, string? cursor = null,
        int? limit = null, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<GroupMessageResponse>>(GroupRoutes.Messages(groupId, channel, cursor, limit),
            cancellationToken);
    }

    // a text in the channel Agent is a prompt, the answer has the run it started
    public Task<SendGroupMessageResponse> SendMessageAsync(Guid groupId, string channel, string text,
        CancellationToken cancellationToken = default)
    {
        return _http.SendForAsync<SendGroupMessageResponse>(HttpMethod.Post, GroupRoutes.Messages(groupId),
            new SendGroupMessageRequest(channel, text), cancellationToken);
    }

    public Task<GroupAgentResponse> GetAgentAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<GroupAgentResponse>(GroupRoutes.Agent(groupId), cancellationToken);
    }

    // a configuration of the group owner, null leaves the group without an agent
    public Task ChooseAgentAsync(Guid groupId, Guid? configurationId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Put, GroupRoutes.Agent(groupId), new ChooseGroupAgentRequest(configurationId),
            cancellationToken);
    }
}
