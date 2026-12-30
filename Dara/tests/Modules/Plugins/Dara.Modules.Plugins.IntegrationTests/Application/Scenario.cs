using Dara.Modules.Identity.Integration.Clients;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ConfirmInstallation;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.InstallPlugin;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetClientInstallations;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetClientManifest;
using Dara.Modules.Plugins.Application.Plugins.Commands;
using Dara.Modules.Plugins.Application.Plugins.Commands.AddPlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.UploadRelease;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugin;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Subscribers;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// the steps most tests of the application layer start with
internal static class Scenario
{
    private const string Usings = "using System;\nusing System.ComponentModel;\nusing System.ComponentModel.DataAnnotations;\n";

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    // a sample plugin built next to the tests
    public static byte[] Sample(string name)
    {
        return File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, $"Dara.Plugins.{name}.dll"));
    }

    // a small plugin compiled in the test, a different version makes a different file
    public static byte[] Plugin(string version = "1.0.0", string members = "public class Tools { public void Run() { } public void Dim(int level) { } }")
    {
        return TestAssemblies.Compile($"{Usings}[assembly: System.Reflection.AssemblyInformationalVersion(\"{version}\")]\nnamespace Sample.Plugin;\n{members}");
    }

    // an account with one plugin host, known to the module when this returns
    public static async Task<(Guid UserId, Guid ClientId)> RegisterAccountAsync(PluginsModuleHost host)
    {
        var userId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        await host.EventBus.PublishAsync(new ClientRegisteredIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, userId, ClientKinds.PluginHost, "Pc"));

        await Eventually.WaitUntilAsync(
            () => host.ReadAsync(rm => rm.Query<PluginSubscriber>().AnyAsync(s => s.Id == new ClientId(clientId), Token)),
            "the subscriber exists");

        return (userId, clientId);
    }

    // on the default server
    public static Task<Guid> AddPluginAsync(PluginsModuleHost host, Guid ownerId, string name, byte[] assembly, params MethodDocumentationInput[] documentation)
    {
        return host.ExecuteAsync<AddPluginCommand, Guid>(new AddPluginCommand(null, ownerId, name, null, assembly, documentation));
    }

    // with a copy of the documentation of the previous release
    public static Task<Guid> UploadReleaseAsync(PluginsModuleHost host, Guid pluginId, byte[] assembly)
    {
        return host.ExecuteAsync<UploadReleaseCommand, Guid>(new UploadReleaseCommand(pluginId, assembly, null));
    }

    public static Task<Guid> InstallAsync(PluginsModuleHost host, Guid clientId, Guid pluginId)
    {
        return host.ExecuteAsync<InstallPluginCommand, Guid>(new InstallPluginCommand(clientId, pluginId));
    }

    public static Task<PluginDetailsDto> GetPluginAsync(PluginsModuleHost host, Guid pluginId)
    {
        return host.QueryAsync<GetPluginQuery, PluginDetailsDto>(new GetPluginQuery(pluginId));
    }

    // every server the module keeps, also a removed one
    public static async Task<List<Guid>> GetServerIdsAsync(PluginsModuleHost host)
    {
        var ids = await host.ReadAsync(read => read.Query<FileStorageServer>().Select(s => s.Id).ToListAsync(Token));
        return ids.Select(id => id.Value).ToList();
    }

    // every plugin of a server, also a removed one
    public static async Task<List<Guid>> GetPluginIdsAsync(PluginsModuleHost host, Guid serverId)
    {
        var id = new FileStorageServerId(serverId);
        var ids = await host.ReadAsync(read => read.Query<Plugin>().Where(p => p.ServerId == id).Select(p => p.Id).ToListAsync(Token));
        return ids.Select(i => i.Value).ToList();
    }

    public static Task<List<InstallationDto>> GetInstallationsAsync(PluginsModuleHost host, Guid clientId)
    {
        return host.QueryAsync<GetClientInstallationsQuery, List<InstallationDto>>(new GetClientInstallationsQuery(clientId));
    }

    public static Task<List<ManifestEntryDto>> GetManifestAsync(PluginsModuleHost host, Guid clientId)
    {
        return host.QueryAsync<GetClientManifestQuery, List<ManifestEntryDto>>(new GetClientManifestQuery(clientId));
    }

    // the client downloaded the current release and confirms it with the hash of the file
    public static async Task ConfirmCurrentReleaseAsync(PluginsModuleHost host, Guid clientId, Guid installationId, Guid pluginId)
    {
        var plugin = await GetPluginAsync(host, pluginId);
        var release = plugin.Releases.Single(r => r.Id == plugin.CurrentReleaseId);
        await host.ExecuteAsync(new ConfirmInstallationCommand(clientId, installationId, release.Id, release.Hash));
    }

    // an account with a plugin of its own, installed and confirmed on its client
    public static async Task<(Guid UserId, Guid ClientId, Guid PluginId, Guid InstallationId)> InstalledPluginAsync(
        PluginsModuleHost host, byte[]? assembly = null, params MethodDocumentationInput[] documentation)
    {
        var (userId, clientId) = await RegisterAccountAsync(host);
        var pluginId = await AddPluginAsync(host, userId, "Tools", assembly ?? Plugin(), documentation);
        var installationId = await InstallAsync(host, clientId, pluginId);
        await ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);

        return (userId, clientId, pluginId, installationId);
    }
}
