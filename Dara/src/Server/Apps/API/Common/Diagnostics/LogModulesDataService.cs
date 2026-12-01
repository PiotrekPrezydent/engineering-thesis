using System.Text;
using Dara.Server.Modules.Groups.Application;
using Dara.Server.Modules.Groups.Application.Groups.GetAvaibleGroups;
using Dara.Server.Modules.Groups.Application.Groups.GetGroupDetails;
using Dara.Server.Modules.Identity.Application;
using Dara.Server.Modules.Identity.Application.GetUser;
using Dara.Server.Modules.Orchestration.Application;
using Dara.Server.Modules.Orchestration.Application.Groups.GetGroupAgentSettings;
using Dara.Server.Modules.Orchestration.Application.Participants.GetParticipantTools;
using Dara.Server.Modules.Plugins.Application;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;
using Dara.Server.Modules.Identity.Application.Clients;
using Dara.Server.Modules.Identity.Application.GetClients;

namespace Dara.Server.Apps.API.Common.Diagnostics;

// the state of every module after the seed, in the log of the host
public class LogModulesDataService
{
    private readonly ILogger<LogModulesDataService> _logger;
    private readonly IIdentityModule _identityModule;
    private readonly IGroupsModule _groupsModule;
    private readonly IPluginsModule _pluginsModule;
    private readonly IOrchestrationModule _orchestrationModule;

    public LogModulesDataService(ILogger<LogModulesDataService> logger, IIdentityModule identityModule, IGroupsModule groupsModule, IPluginsModule pluginsModule, IOrchestrationModule orchestrationModule)
    {
        _logger = logger;
        _identityModule = identityModule;
        _groupsModule = groupsModule;
        _pluginsModule = pluginsModule;
        _orchestrationModule = orchestrationModule;
    }
    
    
    public async Task LogDataAsync()
    {
        StringBuilder sb = new();
        Dictionary<Guid, (string Identifier, string ClientName)> userDetails = new();
        var users = await _identityModule.ExecuteQueryAsync<GetAllUsersQuery, List<(Guid userId, string login)>>(new());

        sb.AppendLine("\nACCOUNTS :::: \n");
        var clients = new List<(string Login, UserClientDto Client)>();
        foreach (var user in users)
        {
            var accountClients = await _identityModule.ExecuteQueryAsync<GetAccountClientsQuery, List<UserClientDto>>(new GetAccountClientsQuery(user.userId));
            clients.AddRange(accountClients.Select(c => (user.login, c)));

            sb.AppendLine($"ID : {user.userId}");
            sb.AppendLine($"LOGIN : {user.login}");
            sb.AppendLine($"CLIENTS : {accountClients.Count}");
            sb.AppendLine();
        }
        _logger.LogInformation(sb.ToString());
        sb.Clear();

        sb.AppendLine("\nCLIENTS :::: \n");
        foreach (var (login, client) in clients)
        {
            var plugins = await _pluginsModule.ExecuteQueryAsync<GetClientInstallationsQuery, IReadOnlyList<InstallationDto>>(new GetClientInstallationsQuery(client.ClientId));
            var tools = await _orchestrationModule.ExecuteQueryAsync<GetParticipantToolsQuery, List<ParticipantToolDto>>(new GetParticipantToolsQuery(client.ClientId));
            userDetails.Add(client.ClientId, ("LOGIN: " + login, "CLIENT-NAME: " + client.Name));

            sb.AppendLine($"ID : {client.ClientId}");
            sb.AppendLine($"LOGIN : {login}");
            sb.AppendLine($"CLIENT-NAME : {client.Name} ({client.ClientType}){(client.IsRevoked ? " REVOKED" : "")}");
            sb.AppendLine($"CONTEXT ENTRIES : {client.Context.Count}");
            sb.AppendLine($"PLUGINS : {plugins.Count}");
            foreach (var plugin in plugins)
            {
                sb.AppendLine();
                sb.AppendLine($"PLUGIN NAME : {plugin.PluginName} STATUS : {plugin.Status} VERSION : {plugin.InstalledVersion ?? plugin.TargetVersion} ENABLED : {plugin.IsEnabled} FUNCTIONS : {plugin.Functions.Count}");
                foreach (var function in plugin.Functions)
                    sb.AppendLine($"\tFUNCTION NAME: {function.Name} --- DESCRIPTION: {function.Description} --- ENABLED: {function.IsEnabled}");

                sb.AppendLine();
            }
            sb.AppendLine($"PARTICIPANT TOOLS : {string.Join(", ", tools.Select(t => t.Name))}");
            sb.AppendLine();
            sb.AppendLine();
        }
        _logger.LogInformation(sb.ToString());
        sb.Clear();
        
        var groups = await _groupsModule.ExecuteQueryAsync<GetAvaibleGroupsQuery, List<AvaibleGroupDto>>(new());
        sb.AppendLine("\nGROUPS :::: \n");
        foreach (var group in groups)
        {
            var details =
                await _groupsModule.ExecuteQueryAsync<GetGroupDetailsQuery, GroupDetailsDto>(new(group.GroupId));
            
            sb.AppendLine($"ID : {details.GroupId}");
            sb.AppendLine($"OWNER : {details.OwnerId} --- {userDetails[details.OwnerId]}");
            sb.AppendLine($"NAME : {details.GroupName}");
            sb.AppendLine($"JOIN CODE : {details.JoinCode}");
            sb.AppendLine($"MEMBERS : {details.Members.Count}");
            var settings = await _orchestrationModule.ExecuteQueryAsync<GetGroupAgentSettingsQuery, GroupAgentSettingsDto?>(new GetGroupAgentSettingsQuery(details.GroupId, details.OwnerId));
            if (settings is not null)
                sb.AppendLine($"AGENT : PREFIX {settings.PromptMessagePrefix} --- PROVIDER {settings.ChatClientProviderName} --- MODEL {settings.ClientModelName} --- ENDPOINT {settings.Endpoint ?? "none"} --- API KEY {(string.IsNullOrEmpty(settings.ApiKey) ? "empty" : "set")}");
            foreach (var member in details.Members)
            {
                sb.AppendLine($"\t{member} --- {userDetails[member]}");
            }
            sb.AppendLine();
            sb.AppendLine();
        }
        _logger.LogInformation(sb.ToString());
        
    }
}