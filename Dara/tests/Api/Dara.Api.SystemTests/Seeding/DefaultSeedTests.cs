using Dara.Api.Common.Seeding;
using Dara.Api.SystemTests.ClientServer;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.RoleAssignments.GetMyAssignments;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.Groups.GetAvaibleGroups;
using Dara.Modules.Groups.Application.Groups.GetGroupDetails;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Clients;
using Dara.Modules.Identity.Application.GetClients;
using Dara.Modules.Identity.Application.GetUser;
using Dara.Modules.Orchestration.Application;
using Dara.Modules.Orchestration.Application.Groups.GetGroupAgentSettings;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.Installations.GetClientInstallations;
using Microsoft.Extensions.Hosting;

namespace Dara.Api.SystemTests.Seeding;

// the api host with --seed: the default folder gives the data the host had before TASK-ENG-060, a broken folder stops
// the start, no flag gives no data, a second seed on the same database stops
public class DefaultSeedTests
{
    [Fact]
    public async Task TheDefaultFolderSeedsAccountsClientsGroupsTheAdministratorAgentSettingsAndPlugins()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var password = "seed-" + Guid.NewGuid().ToString("N");
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, seedPassword: password);

        var users = await host.QueryAsync<IIdentityModule, List<(Guid userId, string login)>>(m =>
            m.ExecuteQueryAsync<GetAllUsersQuery, List<(Guid userId, string login)>>(new GetAllUsersQuery()));
        Assert.Equal(["bob", "room-101"], users.Select(u => u.login).Order());

        var clients = new List<UserClientDto>();
        foreach (var (userId, _) in users)
            clients.AddRange(await host.QueryAsync<IIdentityModule, List<UserClientDto>>(m =>
                m.ExecuteQueryAsync<GetAccountClientsQuery, List<UserClientDto>>(new GetAccountClientsQuery(userId))));
        var login = users.ToDictionary(u => u.userId, u => u.login);
        Assert.Equal(
            ["bob Bob-Laptop Pc", "bob Bob-Phone Phone", "bob Bob-Smartwatch Watch", "room-101 Room-101-Computer-01 Pc", "room-101 Room-101-Computer-02 Pc"],
            clients.Select(c => $"{login[c.UserId]} {c.Name} {c.ClientType}").Order());
        var clientName = clients.ToDictionary(c => c.ClientId, c => c.Name);

        // the panel client of bob administers the server
        var bobPanel = await host.QueryAsync<IIdentityModule, Guid?>(m =>
            m.ExecuteQueryAsync<GetPanelClientIdQuery, Guid?>(new GetPanelClientIdQuery(users.Single(u => u.login == "bob").userId)));
        var assignments = await host.QueryAsync<IAuthorizationModule, List<RoleAssignmentDto>>(m =>
            m.ExecuteQueryAsync<GetMyAssignmentsQuery, List<RoleAssignmentDto>>(new GetMyAssignmentsQuery(bobPanel!.Value)));
        Assert.Contains(assignments, a => a.RoleCode == AuthorizationRoles.ServerAdmin.Code);

        var groups = await host.QueryAsync<IGroupsModule, List<AvaibleGroupDto>>(m =>
            m.ExecuteQueryAsync<GetAvaibleGroupsQuery, List<AvaibleGroupDto>>(new GetAvaibleGroupsQuery()));
        var described = new List<string>();
        foreach (var group in groups)
        {
            var details = await host.QueryAsync<IGroupsModule, GroupDetailsDto>(m =>
                m.ExecuteQueryAsync<GetGroupDetailsQuery, GroupDetailsDto>(new GetGroupDetailsQuery(group.GroupId)));
            var members = details.Members.Where(id => id != details.OwnerId).Select(id => clientName[id]).Order();
            described.Add($"{details.GroupName} {details.JoinCode} {clientName[details.OwnerId]} [{string.Join(", ", members)}]");

            var settings = await host.QueryAsync<IOrchestrationModule, GroupAgentSettingsDto?>(m =>
                m.ExecuteQueryAsync<GetGroupAgentSettingsQuery, GroupAgentSettingsDto?>(new GetGroupAgentSettingsQuery(group.GroupId, details.OwnerId)));
            Assert.Equal(("google", "gemini-3.1-flash-lite"), (settings!.ChatClientProviderName, settings.ClientModelName));
            Assert.True(string.IsNullOrEmpty(settings.ApiKey));
        }

        Assert.Equal(
        [
            "group-1 group-1-jc Bob-Phone [Bob-Laptop, Bob-Smartwatch, Room-101-Computer-01, Room-101-Computer-02]",
            "group-2 group-2-jc Bob-Laptop [Bob-Smartwatch, Room-101-Computer-01, Room-101-Computer-02]",
            "group-3 group-3-jc Bob-Smartwatch [Room-101-Computer-01, Room-101-Computer-02]"
        ], described.Order());

        var installed = new List<string>();
        foreach (var client in clients)
        {
            var installations = await host.QueryAsync<IPluginsModule, IReadOnlyList<InstallationDto>>(m =>
                m.ExecuteQueryAsync<GetClientInstallationsQuery, IReadOnlyList<InstallationDto>>(new GetClientInstallationsQuery(client.ClientId)));
            installed.AddRange(installations.Select(i => $"{client.Name} {i.PluginName}"));
        }

        Assert.Equal(
        [
            "Bob-Laptop Files", "Bob-Laptop Music", "Bob-Phone Files", "Bob-Phone Lights", "Bob-Phone Music", "Bob-Smartwatch Lights",
            "Room-101-Computer-01 Lights", "Room-101-Computer-01 RoomComputer", "Room-101-Computer-02 Lights", "Room-101-Computer-02 RoomComputer"
        ], installed.Order());

        // a second seed on the same database stops with a clear message (TASK-ENG-060-D04)
        var seed = host.Service<IEnumerable<IHostedService>>().OfType<StartupSeedService>().Single();
        var exception = await Assert.ThrowsAsync<SeedException>(() => seed.StartedAsync(cancellationToken));
        Assert.Contains("the seed needs an empty database, it has 2 account(s)", exception.Message);
    }

    [Fact]
    public async Task ABrokenFolderStopsTheStartBeforeTheSeed()
    {
        var folder = Path.Combine(Path.GetTempPath(), "seed-broken-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            foreach (var file in Directory.GetFiles(AppHubTestHost.DefaultSeedFolder))
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            File.Delete(Path.Combine(folder, "authorization.seed.json"));

            var exception = await Assert.ThrowsAsync<SeedValidationException>(() =>
                AppHubTestHost.StartAsync(TestContext.Current.CancellationToken, seedPassword: "seed-password", seedFolder: folder));

            Assert.Equal(["seed-manifest.json: $ref:BobServerAdmin (ServerAdmins) is not defined in any *.seed.json"], exception.Errors);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task WithoutTheFlagTheHostHasNoData()
    {
        await using var host = await AppHubTestHost.StartAsync(TestContext.Current.CancellationToken);

        var users = await host.QueryAsync<IIdentityModule, List<(Guid userId, string login)>>(m =>
            m.ExecuteQueryAsync<GetAllUsersQuery, List<(Guid userId, string login)>>(new GetAllUsersQuery()));
        Assert.Empty(users);
        Assert.Empty(host.Service<IEnumerable<IHostedService>>().OfType<StartupSeedService>());
    }
}
