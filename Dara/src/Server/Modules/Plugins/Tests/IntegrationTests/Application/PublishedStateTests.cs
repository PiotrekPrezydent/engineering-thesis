using Dara.Server.Modules.Identity.Integration;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallation;
using Dara.Server.Modules.Plugins.Application.Installations.EnableInstallationFunction;
using Dara.Server.Modules.Plugins.Application.Installations.GetClientPlugins;
using Dara.Server.Modules.Plugins.Application.Installations.SetInstallationAutoUpdate;
using Dara.Server.Modules.Plugins.Application.Installations.SetInstallationVariable;
using Dara.Server.Modules.Plugins.Application.Installations.UninstallPlugin;
using Dara.Server.Modules.Plugins.Application.Installations.UpdateInstallation;
using Dara.Server.Modules.Plugins.Application.Plugins.BindParameter;
using Dara.Server.Modules.Plugins.Application.Plugins.DefineVariable;
using Dara.Server.Modules.Plugins.Application.Plugins.DescribeFunction;
using Dara.Server.Modules.Plugins.Application.Plugins.DescribeParameter;
using Dara.Server.Modules.Plugins.Application.Plugins.UploadRelease;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Dara.Server.Modules.Plugins.Domain.Types;
using Dara.Server.Modules.Plugins.Integration;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// what the model and the client device get after every change of an installation
public class PublishedStateTests
{
    private const string Members = "public class Tools { public void Run() { } public bool Dim(int c, int a, int b = 5) { return true; } }";

    // the installation is confirmed and enabled, no function is enabled yet
    private static async Task<(Guid ClientId, Guid PluginId, Guid InstallationId)> EnabledInstallationAsync(PluginsModuleHost host, byte[]? assembly = null)
    {
        var (_, clientId, _, pluginId, installationId) = await Scenario.InstalledPluginAsync(host, assembly ?? Scenario.Plugin(members: Members));
        await host.ExecuteAsync(new EnableInstallationCommand(installationId));

        return (clientId, pluginId, installationId);
    }

    private static async Task<Guid> FunctionIdAsync(PluginsModuleHost host, Guid clientId, string name)
    {
        return (await Scenario.GetInstallationsAsync(host, clientId)).Single().Functions.Single(f => f.Name == name).Id;
    }

    private static Task<InstalledPluginFunctionsChangedIntegrationEvent> WaitForStateAsync(
        PluginsModuleHost host, Guid installationId, Func<InstalledPluginFunctionsChangedIntegrationEvent, bool> match, string description)
    {
        return host.WaitForPublishedAsync(e => e.PluginInstallationId == installationId && match(e), description);
    }

    [Fact]
    public async Task EnabledFunctionIsPublishedWithItsSignatureAndDescriptions()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (clientId, pluginId, installationId) = await EnabledInstallationAsync(host);
        await host.ExecuteAsync(new DescribeFunctionCommand(pluginId, "Tools.Dim", "Dims the light"));
        await host.ExecuteAsync(new DescribeParameterCommand(pluginId, "Tools.Dim", "a", "How bright"));
        // each description republishes the installation, enabling a function right away would race that cascade
        await host.WaitForCascadesAsync();

        await host.ExecuteAsync(new EnableInstallationFunctionCommand(installationId, "Tools.Dim"));

        var functionId = await FunctionIdAsync(host, clientId, "Tools.Dim");
        var state = await WaitForStateAsync(host, installationId, e => e.Functions.Any(f => f.Description == "Dims the light"), "a state with the described tool");
        var tool = Assert.Single(state.Functions);
        Assert.Equal(clientId, state.ClientId);
        Assert.Equal(functionId, tool.FunctionId);
        Assert.Equal("Tools.Dim", tool.Name);
        Assert.Equal(["c", "a", "b"], tool.Parameters.Select(p => p.Name));
        Assert.Equal([true, true, false], tool.Parameters.Select(p => p.IsRequired));
        Assert.Equal(["", "How bright", ""], tool.Parameters.Select(p => p.Description));
        Assert.Equal([null, null, "5"], tool.Parameters.Select(p => p.DefaultJson));
        Assert.All(tool.Parameters, p => Assert.Equal("integer", p.Type.Kind));
        Assert.Equal("boolean", tool.Returns!.Kind);
        Assert.Contains(host.PublishedClientChanges, e => e.ClientId == clientId);
    }

    [Fact]
    public async Task FixedParameterIsLeftOutAndPresetOneIsOptionalWithTheValueOfTheInstallation()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (clientId, pluginId, installationId) = await EnabledInstallationAsync(host);
        var fixedId = await host.ExecuteAsync<DefineVariableCommand, Guid>(new DefineVariableCommand(pluginId, "fixed", new IntegerType(), "1"));
        var presetId = await host.ExecuteAsync<DefineVariableCommand, Guid>(new DefineVariableCommand(pluginId, "preset", new IntegerType(), "3"));
        await host.ExecuteAsync(new BindParameterCommand(pluginId, "Tools.Dim", "a", fixedId, BindingMode.Fixed));
        await host.ExecuteAsync(new BindParameterCommand(pluginId, "Tools.Dim", "c", presetId, BindingMode.Preset));
        await host.WaitForCascadesAsync();
        await host.ExecuteAsync(new EnableInstallationFunctionCommand(installationId, "Tools.Dim"));

        var byDefault = await WaitForStateAsync(host, installationId, e => e.Functions.Any(f => f.Parameters.Any(p => p.Name == "c" && p.DefaultJson == "3")), "the plugin default of the preset");
        var tool = Assert.Single(byDefault.Functions);
        Assert.Equal(["c", "b"], tool.Parameters.Select(p => p.Name));
        var preset = tool.Parameters.Single(p => p.Name == "c");
        Assert.False(preset.IsRequired);
        Assert.Equal("3", preset.DefaultJson);

        await host.ExecuteAsync(new SetInstallationVariableCommand(installationId, presetId, "7"));

        var changed = await WaitForStateAsync(host, installationId, e => e.Functions.Any(f => f.Parameters.Any(p => p.Name == "c" && p.DefaultJson == "7")), "the value of the installation");
        Assert.True(changed.Version > byDefault.Version);
        Assert.Equal(clientId, changed.ClientId);
    }

    [Fact]
    public async Task UninstallPublishesAnEmptyStateWithANewerVersion()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (clientId, pluginId, installationId) = await EnabledInstallationAsync(host);
        await host.ExecuteAsync(new EnableInstallationFunctionCommand(installationId, "Tools.Run"));
        var last = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 1, "the tool");

        await host.ExecuteAsync(new UninstallPluginCommand(clientId, pluginId));

        var empty = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 0 && e.Version > last.Version, "an empty state after uninstall");
        Assert.Equal(clientId, empty.ClientId);
    }

    [Fact]
    public async Task RevokedClientPublishesAnEmptyStateWithANewerVersion()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId, _, _, installationId) = await Scenario.InstalledPluginAsync(host, Scenario.Plugin(members: Members));
        await host.ExecuteAsync(new EnableInstallationCommand(installationId));
        await host.ExecuteAsync(new EnableInstallationFunctionCommand(installationId, "Tools.Run"));
        var last = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 1, "the tool");

        await host.EventBus.PublishAsync(new UserClientRevokedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, userId));

        await WaitForStateAsync(host, installationId, e => e.Functions.Count == 0 && e.Version > last.Version, "an empty state after the revoke");
    }

    [Fact]
    public async Task ChangedDescriptionPublishesTheStateAgain()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, pluginId, installationId) = await EnabledInstallationAsync(host);
        await host.ExecuteAsync(new EnableInstallationFunctionCommand(installationId, "Tools.Run"));
        var before = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 1, "the tool");
        // a notification of an earlier change still in the outbox reads the new description with the old version
        await host.WaitForCascadesAsync();

        await host.ExecuteAsync(new DescribeFunctionCommand(pluginId, "Tools.Run", "Runs the tool"));

        var after = await WaitForStateAsync(host, installationId, e => e.Functions.Any(f => f.Description == "Runs the tool"), "the new description");
        Assert.True(after.Version > before.Version);
    }

    [Fact]
    public async Task ClientGetsTargetReleaseAvailableFunctionsBindingsAndMergedValues()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (clientId, pluginId, installationId) = await EnabledInstallationAsync(host);
        var presetId = await host.ExecuteAsync<DefineVariableCommand, Guid>(new DefineVariableCommand(pluginId, "preset", new IntegerType(), "3"));
        var otherId = await host.ExecuteAsync<DefineVariableCommand, Guid>(new DefineVariableCommand(pluginId, "other", new IntegerType(), "9"));
        await host.ExecuteAsync(new BindParameterCommand(pluginId, "Tools.Dim", "a", presetId, BindingMode.Fixed));
        await host.ExecuteAsync(new BindParameterCommand(pluginId, "Tools.Dim", "b", otherId, BindingMode.Preset));
        await host.WaitForCascadesAsync();
        await host.ExecuteAsync(new EnableInstallationFunctionCommand(installationId, "Tools.Dim"));
        await host.ExecuteAsync(new SetInstallationVariableCommand(installationId, presetId, "7"));

        // the test updates by hand, the auto-update cascade would race it on the version of the installation
        await host.ExecuteAsync(new SetInstallationAutoUpdateCommand(installationId, false));
        var installedRelease = (await Scenario.GetPluginAsync(host, pluginId)).CurrentReleaseId;
        var nextReleaseId = await host.ExecuteAsync<UploadReleaseCommand, Guid>(new UploadReleaseCommand(pluginId, Scenario.Plugin("2.0.0", Members)));
        await host.WaitForCascadesAsync();
        await host.ExecuteAsync(new UpdateInstallationCommand(installationId, nextReleaseId));

        var plugin = Assert.Single(await host.QueryAsync<GetClientPluginsQuery, IReadOnlyList<ClientPluginDto>>(new GetClientPluginsQuery(clientId)));
        var releases = (await Scenario.GetPluginAsync(host, pluginId)).Releases;
        var next = releases.Single(r => r.Id == nextReleaseId);
        var installed = releases.Single(r => r.Id == installedRelease);
        Assert.NotEqual(installedRelease, nextReleaseId);
        Assert.Equal((installationId, "Tools", nextReleaseId, next.Hash, true), (plugin.PluginInstallationId, plugin.PluginName, plugin.ReleaseId, plugin.ReleaseHash, plugin.IsEnabled));
        // the update is not confirmed yet, the client still runs the confirmed release
        Assert.Equal((installed.Id, installed.Hash), (plugin.InstalledReleaseId, plugin.InstalledReleaseHash));

        var function = Assert.Single(plugin.Functions);
        Assert.Equal(await FunctionIdAsync(host, clientId, "Tools.Dim"), function.FunctionId);
        Assert.Equal(("Sample.Plugin.Tools", "Dim"), (function.TypeName, function.MethodName));
        Assert.Equal([new ClientBindingDto("a", "preset", "Fixed"), new ClientBindingDto("b", "other", "Preset")], function.Bindings);
        Assert.Equal([new ClientVariableDto("other", "9"), new ClientVariableDto("preset", "7")], plugin.Variables);
    }
}
