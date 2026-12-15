using Dara.Clients.Sdk.Api.Authorization;
using Dara.Clients.Sdk.Api.Groups;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Api.Identity;
using Dara.Clients.Sdk.Api.Plugins;

namespace Dara.Clients.Sdk.Api;

// the http api of a client token, one class per area of routes; a refusal is a DaraApiException with the code of the
// problem, lists come as ListResponse. The hub only brings signals, the data always comes from here
public sealed class DaraApi
{
    private readonly DaraHttpClient _http;

    internal DaraApi(DaraHttpClient http)
    {
        _http = http;
        Account = new AccountApi(http);
        Clients = new ClientsApi(http);
        Users = new UsersApi(http);
        Authorization = new AuthorizationApi(http);
        Groups = new GroupsApi(http);
        AgentOwners = new AgentOwnersApi(http);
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
    public AgentOwnersApi AgentOwners { get; }
    public AgentRunsApi AgentRuns { get; }
    public ToolCallsApi ToolCalls { get; }
    public StorageServersApi StorageServers { get; }
    public PluginsApi Plugins { get; }
    public InstallationsApi Installations { get; }

    // the client these requests act for, null for the client of the session itself
    public Guid? ActingClientId => _http.ActingClientId;

    // the same api with X-Act-As on every http request; the session, the hub and the local plugins stay of this client
    public DaraApi ActingAs(Guid clientId)
    {
        return new DaraApi(_http.ActingAs(clientId));
    }
}
