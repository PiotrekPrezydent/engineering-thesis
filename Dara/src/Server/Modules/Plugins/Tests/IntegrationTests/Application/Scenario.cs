using Dara.Server.Modules.Identity.Integration;
using Dara.Server.Modules.Plugins.Application.Collections.CreateCollection;
using Dara.Server.Modules.Plugins.Application.Installations.ConfirmInstallation;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;
using Dara.Server.Modules.Plugins.Application.Installations.InstallPlugin;
using Dara.Server.Modules.Plugins.Application.Plugins.AddPlugin;
using Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// the steps most tests of the application layer start with
internal static class Scenario
{
    private const string Usings = "using System;\nusing System.ComponentModel;\nusing System.ComponentModel.DataAnnotations;\n";

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    // a sample plugin built next to the tests
    public static byte[] Sample(string name)
    {
        return File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, $"Clients.Plugins.{name}.dll"));
    }

    // a small plugin compiled in the test, a different version makes a different file
    public static byte[] Plugin(string version = "1.0.0", string members = "public class Tools { public void Run() { } public void Dim(int level) { } }")
    {
        return TestAssemblies.Compile($"{Usings}[assembly: System.Reflection.AssemblyInformationalVersion(\"{version}\")]\nnamespace Sample.Plugin;\n{members}");
    }

    // an account with one client, both known to the module when this returns
    public static async Task<(Guid UserId, Guid ClientId)> RegisterAccountAsync(PluginsModuleHost host)
    {
        var userId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        await host.EventBus.PublishAsync(new NewUserCreatedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, userId, Guid.NewGuid()));
        await host.EventBus.PublishAsync(new UserClientRegisteredIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, userId, "pc", "Pc"));

        await PluginsModuleHost.WaitUntilAsync(
            () => host.ReadAsync(async rm =>
                await rm.Query<CollectionSubscriber>().AnyAsync(s => s.Id == new UserId(userId), Token)
                && await rm.Query<ClientPluginRegistry>().AnyAsync(r => r.Id == new ClientId(clientId), Token)),
            "the subscriber and the registry exist");

        return (userId, clientId);
    }

    public static Task<Guid> CreateCollectionAsync(PluginsModuleHost host, Guid creatorId, string name = "Home", bool isDefault = false)
    {
        return host.ExecuteAsync<CreateCollectionCommand, Guid>(new CreateCollectionCommand(creatorId, name, null, isDefault));
    }

    public static Task<Guid> AddPluginAsync(PluginsModuleHost host, Guid collectionId, string name, byte[] assembly)
    {
        return host.ExecuteAsync<AddPluginCommand, Guid>(new AddPluginCommand(collectionId, name, assembly));
    }

    public static Task<Guid> InstallAsync(PluginsModuleHost host, Guid clientId, Guid pluginId)
    {
        return host.ExecuteAsync<InstallPluginCommand, Guid>(new InstallPluginCommand(clientId, pluginId));
    }

    public static Task<PluginDetailsDto> GetPluginAsync(PluginsModuleHost host, Guid pluginId)
    {
        return host.QueryAsync<GetPluginQuery, PluginDetailsDto>(new GetPluginQuery(pluginId));
    }

    public static Task<IReadOnlyList<InstallationDto>> GetInstallationsAsync(PluginsModuleHost host, Guid clientId)
    {
        return host.QueryAsync<GetClientInstallationsQuery, IReadOnlyList<InstallationDto>>(new GetClientInstallationsQuery(clientId));
    }

    // the client downloaded the current release and confirms it with the hash of the file
    public static async Task ConfirmCurrentReleaseAsync(PluginsModuleHost host, Guid clientId, Guid installationId, Guid pluginId)
    {
        var plugin = await GetPluginAsync(host, pluginId);
        var release = plugin.Releases.Single(r => r.Id == plugin.CurrentReleaseId);
        await host.ExecuteAsync(new ConfirmInstallationCommand(clientId, installationId, release.Id, release.Hash));
    }

    // an account with a collection of its own, a plugin in it and the plugin installed and confirmed on its client
    public static async Task<(Guid UserId, Guid ClientId, Guid CollectionId, Guid PluginId, Guid InstallationId)> InstalledPluginAsync(
        PluginsModuleHost host, byte[]? assembly = null)
    {
        var (userId, clientId) = await RegisterAccountAsync(host);
        var collectionId = await CreateCollectionAsync(host, userId);
        var pluginId = await AddPluginAsync(host, collectionId, "Tools", assembly ?? Plugin());
        var installationId = await InstallAsync(host, clientId, pluginId);
        await ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);

        return (userId, clientId, collectionId, pluginId, installationId);
    }
}
