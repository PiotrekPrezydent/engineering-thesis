using Dara.Modules.Identity.Integration.Clients;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationSettings;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ReportInstallationFailure;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.UninstallPlugin;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;
using Dara.Modules.Plugins.Application.Plugins.Commands;
using Dara.Modules.Plugins.Application.Plugins.Commands.ChangeDocumentation;
using Dara.Modules.Plugins.Integration.PluginInstallations;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// what the model and the client device get after every change of an installation
public class PublishedStateTests
{
    private const string Members = "public class Tools { public void Run() { } public bool Dim(int c, int a, int b = 5) { return true; } }";

    // an installation may set c and a, the model never sees b
    private static readonly MethodDocumentationInput Dim = new("Tools.Dim", "Dims the light",
    [
        new ParameterDocumentationInput("c", "", IsConfigurable: true, IsHidden: false),
        new ParameterDocumentationInput("a", "How bright", IsConfigurable: true, IsHidden: false),
        new ParameterDocumentationInput("b", "", IsConfigurable: true, IsHidden: true)
    ]);

    private static Task<InstalledPluginFunctionsChangedIntegrationEvent> WaitForStateAsync(
        PluginsModuleHost host, Guid installationId, Func<InstalledPluginFunctionsChangedIntegrationEvent, bool> match, string description)
    {
        return host.Published.WaitForAsync<InstalledPluginFunctionsChangedIntegrationEvent>(e => e.PluginInstallationId == installationId && match(e), description);
    }

    [Fact]
    public async Task InstalledMethodIsPublishedWithItsSignatureAndDescriptions()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var documentation = new MethodDocumentationInput("Tools.Dim", "Dims the light", [new ParameterDocumentationInput("a", "How bright", false, false)]);

        var (userId, clientId, _, installationId) = await Scenario.InstalledPluginAsync(host, Scenario.Plugin(members: Members), documentation);

        var state = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 2, "a state with both tools");
        var tool = state.Functions.Single(f => f.MethodKey == "Tools.Dim");
        Assert.Equal(clientId, state.ClientId);
        Assert.Equal("Dims the light", tool.Description);
        Assert.Equal(["c", "a", "b"], tool.Parameters.Select(p => p.Name));
        Assert.Equal([true, true, false], tool.Parameters.Select(p => p.IsRequired));
        Assert.Equal(["", "How bright", ""], tool.Parameters.Select(p => p.Description));
        Assert.Equal([null, null, "5"], tool.Parameters.Select(p => p.DefaultJson));
        Assert.All(tool.Parameters, p => Assert.Equal("integer", p.Type.Kind));
        Assert.Equal("boolean", tool.Returns!.Kind);
        Assert.Contains(host.Published.Of<ClientPluginsChangedIntegrationEvent>(), e => (e.UserId, e.ClientId) == (userId, clientId));
    }

    [Fact]
    public async Task ModelDoesNotSeeFixedAndHiddenParametersNorTheValueOfADefaultOne()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, installationId) = await Scenario.InstalledPluginAsync(host, Scenario.Plugin(members: Members), Dim);

        await host.ExecuteAsync(new ChangeInstallationSettingsCommand(installationId, clientId,
            [new SettingToSave("fixed_parameter_value", "Tools.Dim", "a", "1"), new SettingToSave("default_parameter_value", "Tools.Dim", "c", "3")]));

        var state = await WaitForStateAsync(host, installationId, e => e.Functions.Any(f => f.Parameters.Count == 1), "a state with the settings");
        var parameter = Assert.Single(state.Functions.Single(f => f.MethodKey == "Tools.Dim").Parameters);
        Assert.Equal(("c", false, null), (parameter.Name, parameter.IsRequired, parameter.DefaultJson));
    }

    // the method and the parameter exist, so only the missing part can be the reason
    [Theory]
    [InlineData("disable_method", null, null, null)]
    [InlineData("fixed_parameter_value", "Tools.Dim", null, "1")]
    [InlineData("fixed_parameter_value", "Tools.Dim", "a", null)]
    [InlineData("default_parameter_value", "Tools.Dim", "a", null)]
    public async Task SettingWithoutOneOfItsPartsIsRefused(string kind, string? method, string? parameter, string? value)
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, installationId) = await Scenario.InstalledPluginAsync(host, Scenario.Plugin(members: Members), Dim);

        await Assert.ThrowsAsync<IncompleteSettingException>(() => host.ExecuteAsync(
            new ChangeInstallationSettingsCommand(installationId, clientId, [new SettingToSave(kind, method, parameter, value)])));

        Assert.Empty(Assert.Single(await Scenario.GetInstallationsAsync(host, clientId)).Settings);
    }

    // nobody would give the value: the model does not see the parameter and the method has no default
    [Fact]
    public async Task MethodWithAHiddenParameterIsPublishedOnceTheParameterHasAValue()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var documentation = new MethodDocumentationInput("Tools.Dim", "", [new ParameterDocumentationInput("a", "", IsConfigurable: true, IsHidden: true)]);
        var (_, clientId, _, installationId) = await Scenario.InstalledPluginAsync(host, Scenario.Plugin(members: Members), documentation);
        var without = await WaitForStateAsync(host, installationId, e => e.Functions.Count > 0, "a state with a tool");
        Assert.Equal(["Tools.Run"], without.Functions.Select(f => f.MethodKey));

        await host.ExecuteAsync(new ChangeInstallationSettingsCommand(installationId, clientId, [new SettingToSave("fixed_parameter_value", "Tools.Dim", "a", "1")]));

        var with = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 2, "a state with both tools");
        Assert.Equal(["c", "b"], with.Functions.Single(f => f.MethodKey == "Tools.Dim").Parameters.Select(p => p.Name));
    }

    // the parameter is gone or takes another type, so the user has to look at the settings of the method first
    [Theory]
    [InlineData("int c")]
    [InlineData("int c, bool a")]
    public async Task MethodWhoseFixedValueNoLongerFitsIsNotPublished(string nextParameters)
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, installationId) = await Scenario.InstalledPluginAsync(host, Scenario.Plugin(members: Members), Dim);
        await host.ExecuteAsync(new ChangeInstallationSettingsCommand(installationId, clientId,
            [new SettingToSave("fixed_parameter_value", "Tools.Dim", "a", "1"), new SettingToSave("default_parameter_value", "Tools.Dim", "c", "3")]));
        var state = await WaitForStateAsync(host, installationId, e => e.Functions.Any(f => f.Parameters.Count == 1), "a state with the settings");
        await host.WaitForEmptyQueuesAsync();

        await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("2.0.0", $"public class Tools {{ public void Run() {{ }} public bool Dim({nextParameters}) {{ return true; }} }}"));
        await host.WaitForEmptyQueuesAsync();
        await Scenario.ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);

        await WaitForStateAsync(host, installationId, e => e.SourceSequence > state.SourceSequence && e.Functions.Count > 0 && e.Functions.All(f => f.MethodKey == "Tools.Run"),
            "a state with the other method only");
        var installation = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal([("a", true), ("c", false)], installation.Settings.Select(s => (s.ParameterName!, s.IsOutdated)));
    }

    // the client needs the methods to try again, the model must not call them
    [Fact]
    public async Task ReleaseTheClientCannotLoadAnyMoreGivesTheModelNothingUntilItWorks()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, installationId) = await Scenario.InstalledPluginAsync(host);
        var last = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 2, "the tools");
        var releaseId = (await Scenario.GetPluginAsync(host, pluginId)).CurrentReleaseId;

        await host.ExecuteAsync(new ReportInstallationFailureCommand(clientId, installationId, releaseId, "missing dependency"));

        var empty = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 0 && e.SourceSequence > last.SourceSequence, "an empty state");
        var entry = Assert.Single(await Scenario.GetManifestAsync(host, clientId));
        Assert.Equal((true, 2), (entry.HasFailed, entry.Methods.Count));

        await Scenario.ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);

        await WaitForStateAsync(host, installationId, e => e.Functions.Count == 2 && e.SourceSequence > empty.SourceSequence, "the tools again");
        Assert.False(Assert.Single(await Scenario.GetManifestAsync(host, clientId)).HasFailed);
    }

    // the user sees which settings the device uses only until the update, and a save with them keeps them
    [Fact]
    public async Task SettingsOfTheRunningReleaseAreShownDuringAnUpdate()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, installationId) = await Scenario.InstalledPluginAsync(host, Scenario.Plugin(members: Members), Dim);
        SettingToSave[] settings = [new("disable_method", "Tools.Run", null, null), new("fixed_parameter_value", "Tools.Dim", "a", "1")];
        await host.ExecuteAsync(new ChangeInstallationSettingsCommand(installationId, clientId, settings));
        Assert.Null(Assert.Single(await Scenario.GetInstallationsAsync(host, clientId)).InstalledMethods);

        await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("2.0.0", "public class Tools { public bool Dim(int c, int a, int b = 5) { return true; } }"));
        await host.WaitForEmptyQueuesAsync();
        await host.ExecuteAsync(new ChangeInstallationSettingsCommand(installationId, clientId, settings));

        var updating = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(["Tools.Dim"], updating.Methods.Select(m => m.MethodKey));
        Assert.Equal(["Tools.Dim", "Tools.Run"], updating.InstalledMethods!.Select(m => m.MethodKey).Order());
        Assert.Equal([("Tools.Run", true, true), ("Tools.Dim", false, true)], updating.Settings.Select(s => (s.MethodKey, s.IsOutdated, s.FitsInstalledRelease)));

        await Scenario.ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);

        var updated = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Null(updated.InstalledMethods);
        Assert.Equal([("Tools.Run", true, false), ("Tools.Dim", false, true)], updated.Settings.Select(s => (s.MethodKey, s.IsOutdated, s.FitsInstalledRelease)));
    }

    [Fact]
    public async Task UninstallPublishesANewerEmptyState()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, installationId) = await Scenario.InstalledPluginAsync(host);
        var last = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 2, "the tools");

        await host.ExecuteAsync(new UninstallPluginCommand(installationId, clientId));

        var empty = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 0 && e.SourceSequence > last.SourceSequence, "an empty state after uninstall");
        Assert.Equal(clientId, empty.ClientId);
    }

    [Fact]
    public async Task RevokedClientPublishesANewerEmptyState()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId, _, installationId) = await Scenario.InstalledPluginAsync(host);
        var last = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 2, "the tools");

        await host.EventBus.PublishAsync(new ClientRevokedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, userId, ClientKinds.PluginHost, Guid.NewGuid()));

        await WaitForStateAsync(host, installationId, e => e.Functions.Count == 0 && e.SourceSequence > last.SourceSequence, "an empty state after the revoke");
    }

    [Fact]
    public async Task ChangedDescriptionPublishesTheStateAgain()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, _, pluginId, installationId) = await Scenario.InstalledPluginAsync(host);
        var before = await WaitForStateAsync(host, installationId, e => e.Functions.Count == 2, "the tools");
        // a notification of an earlier change still in the outbox reads the new description with the old sequence
        await host.WaitForEmptyQueuesAsync();

        await host.ExecuteAsync(new ChangeDocumentationCommand(pluginId, [new MethodDocumentationInput("Tools.Run", "Runs the tool", [])]));

        var after = await WaitForStateAsync(host, installationId, e => e.Functions.Any(f => f.Description == "Runs the tool"), "the new description");
        Assert.True(after.SourceSequence > before.SourceSequence);
    }

    [Fact]
    public async Task ManifestHasBothReleasesAndTheMethodsWithDefaultAndFixedValues()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, installationId) = await Scenario.InstalledPluginAsync(host, Scenario.Plugin(members: Members), Dim);
        await host.ExecuteAsync(new ChangeInstallationSettingsCommand(installationId, clientId,
            [new SettingToSave("disable_method", "Tools.Run", null, null), new SettingToSave("fixed_parameter_value", "Tools.Dim", "a", "7"), new SettingToSave("default_parameter_value", "Tools.Dim", "c", "3")]));

        var nextReleaseId = await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("2.0.0", Members));
        await host.WaitForEmptyQueuesAsync();

        var entry = Assert.Single(await Scenario.GetManifestAsync(host, clientId));
        var releases = (await Scenario.GetPluginAsync(host, pluginId)).Releases;
        var next = releases.Single(r => r.Id == nextReleaseId);
        var installed = releases.Single(r => r.Id != nextReleaseId);
        Assert.Equal((installationId, "Tools", next.Id, next.Hash), (entry.PluginInstallationId, entry.PluginName, entry.ReleaseId, entry.ReleaseHash));
        // the update is not confirmed yet, the client still runs the confirmed release
        Assert.Equal((installed.Id, installed.Hash), (entry.InstalledReleaseId, entry.InstalledReleaseHash));

        var method = Assert.Single(entry.Methods);
        Assert.Equal(("Tools.Dim", "Sample.Plugin.Tools", "Dim"), (method.MethodKey, method.TypeFullName, method.MethodName));
        Assert.Equal([new ManifestValueDto("c", "3")], method.DefaultValues);
        // the hidden parameter keeps its c# default
        Assert.Equal([new ManifestValueDto("a", "7"), new ManifestValueDto("b", "5")], method.FixedValues);
    }
}
