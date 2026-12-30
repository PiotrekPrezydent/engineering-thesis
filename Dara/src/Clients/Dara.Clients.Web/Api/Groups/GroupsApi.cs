using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;

namespace Dara.Clients.Web.Api.Groups;

// the groups of the client the panel acts for: list, create, read, rename, delete, join, leave, members, join code
public sealed class GroupsApi(PanelHttp http)
{
    // actAs reads the groups of one client (the control of a client), else of the acting client
    public Task<ApiResult<List<GroupSummaryResponse>>> GetListAsync(Guid? actAs = null, CancellationToken cancellation = default)
        => http.GetListAsync<GroupSummaryResponse>(GroupRoutes.Groups, cancellation, actAs);

    public Task<ApiResult<CreateGroupResponse>> CreateAsync(string name, CancellationToken cancellation = default)
        => http.PostAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest(name), cancellation);

    public Task<ApiResult<GroupResponse>> GetAsync(Guid groupId, CancellationToken cancellation = default)
        => http.GetAsync<GroupResponse>(GroupRoutes.Group(groupId), cancellation);

    public Task<ApiResult> RenameAsync(Guid groupId, string name, CancellationToken cancellation = default)
        => http.PatchAsync(GroupRoutes.Group(groupId), new RenameGroupRequest(name), cancellation);

    public Task<ApiResult> DeleteAsync(Guid groupId, CancellationToken cancellation = default)
        => http.DeleteAsync(GroupRoutes.Group(groupId), cancellation);

    // 403 invalid_join_code, 409 already_member
    public Task<ApiResult> JoinAsync(Guid groupId, string joinCode, CancellationToken cancellation = default)
        => http.PostAsync(GroupRoutes.Join(groupId), new JoinGroupRequest(joinCode), cancellation);

    // 409 owner_cannot_leave
    public Task<ApiResult> LeaveAsync(Guid groupId, CancellationToken cancellation = default)
        => http.PostAsync(GroupRoutes.Leave(groupId), null, cancellation);

    // 409 owner_cannot_be_removed
    public Task<ApiResult> RemoveMemberAsync(Guid groupId, Guid memberId, CancellationToken cancellation = default)
        => http.DeleteAsync(GroupRoutes.Member(groupId, memberId), cancellation);

    // a new join code; without expiresAt it does not expire
    public Task<ApiResult<JoinCodeResponse>> RegenerateJoinCodeAsync(Guid groupId, DateTime? expiresAt = null, CancellationToken cancellation = default)
        => http.PostAsync<JoinCodeResponse>(GroupRoutes.JoinCode(groupId), new RegenerateJoinCodeRequest(expiresAt), cancellation);
}
