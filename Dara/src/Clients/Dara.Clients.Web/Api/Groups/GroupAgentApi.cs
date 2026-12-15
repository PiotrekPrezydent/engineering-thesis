using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;

namespace Dara.Clients.Web.Api.Groups;

// the agent configuration chosen for a group: name, provider and model to read, the choice for the owner
public sealed class GroupAgentApi(PanelHttp http)
{
    public Task<ApiResult<GroupAgentResponse>> GetAsync(Guid groupId, CancellationToken cancellation = default)
        => http.GetAsync<GroupAgentResponse>(GroupRoutes.Agent(groupId), cancellation);

    // null leaves the group without an agent
    public Task<ApiResult> ChooseAsync(Guid groupId, Guid? agentConfigurationId, CancellationToken cancellation = default)
        => http.PutAsync(GroupRoutes.Agent(groupId), new ChooseGroupAgentRequest(agentConfigurationId), cancellation);
}
