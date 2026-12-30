using Dara.Clients.Sdk.Api.Authorization;
using Dara.Clients.Sdk.Api.Groups;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Api.Identity;
using Dara.Clients.Sdk.Api.Plugins;

namespace Dara.Clients.Sdk.Api;

// the http api of a client token, one class per area of routes, without the routes only the panel of the account may use; a
// refusal is a DaraApiException with the code of the problem, lists come as ListResponse. The hub only brings signals, the
// data always comes from here
public sealed class DaraApi
{
    internal DaraApi(DaraHttpClient http)
    {
        Account = new AccountApi(http);
        Clients = new ClientsApi(http);
        Users = new UsersApi(http);
        Authorization = new AuthorizationApi(http);
        Groups = new GroupsApi(http);
        AgentRuns = new AgentRunsApi(http);
        ToolCalls = new ToolCallsApi(http);
        StorageServers = new StorageServersApi(http);
        Plugins = new PluginsApi(http);
        Installations = new InstallationsApi(http);
    }

    public AccountApi Account { get; }
    public ClientsApi Clients { get; }
    public UsersApi Users { get; }
    public AuthorizationApi Authorization { get; }
    public GroupsApi Groups { get; }
    public AgentRunsApi AgentRuns { get; }
    public ToolCallsApi ToolCalls { get; }
    public StorageServersApi StorageServers { get; }
    public PluginsApi Plugins { get; }
    public InstallationsApi Installations { get; }
}
