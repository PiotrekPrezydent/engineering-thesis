using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Identity.Integration.Clients;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.AcceptDocumentation;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationSettings;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationTarget;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ConfirmInstallation;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.InstallPlugin;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ReportInstallationFailure;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.UninstallPlugin;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugins;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.Subscribers.Rules;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// a plugin goes from the server to a client: install, confirm by the client, change the settings
public class InstallationFlowTests
{
    private static Task<List<PluginSummaryDto>> GetInstallableAsync(PluginsModuleHost host, Guid pluginId, Guid clientId)
    {
        return host.QueryAsync<GetPluginsQuery, List<PluginSummaryDto>>(new GetPluginsQuery([pluginId], null, clientId));
    }

    [Fact]
    public async Task InstallConfirmAndDisableAMethod()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, userId, "Lights", Scenario.Sample("Lights"));
        Assert.False(Assert.Single(await GetInstallableAsync(host, pluginId, clientId)).IsInstalled);

        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);

        var pending = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal((installationId, clientId), (pending.Id, pending.SubscriberId));
        Assert.Equal(nameof(InstallationStatus.Pending), pending.Status);
        Assert.Empty(Assert.Single(await Scenario.GetManifestAsync(host, clientId)).Methods);
        Assert.True(Assert.Single(await GetInstallableAsync(host, pluginId, clientId)).IsInstalled);
        await Assert.ThrowsAsync<PluginAlreadyInstalledException>(() => Scenario.InstallAsync(host, clientId, pluginId));

        await Scenario.ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);

        var installed = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(nameof(InstallationStatus.Installed), installed.Status);
        Assert.Equal(installed.TargetReleaseId, installed.InstalledReleaseId);
        Assert.Equal(4, installed.Methods.Count);
        Assert.Equal(4, Assert.Single(await Scenario.GetManifestAsync(host, clientId)).Methods.Count);

        await host.ExecuteAsync(new ChangeInstallationSettingsCommand(installationId, clientId, [new SettingToSave("disable_method", "Lights.Switch", null, null)]));

        var changed = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(new InstallationSettingDto("disable_method", "Lights.Switch", null, null, false), Assert.Single(changed.Settings));
        Assert.Equal(
            ["Lights.GetLights", "Lights.SetBrightness", "Lights.SetColor"],
            Assert.Single(await Scenario.GetManifestAsync(host, clientId)).Methods.Select(m => m.MethodKey).Order());
    }

    [Fact]
    public async Task ConfirmationOfAnotherFileIsRefusedAndTheInstallationWaits()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, userId, "Tools", Scenario.Plugin());
        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);
        var releaseId = (await Scenario.GetPluginAsync(host, pluginId)).CurrentReleaseId;

        await AssertBrokenAsync<ReportedHashMustMatchReleaseRule>(
            () => host.ExecuteAsync(new ConfirmInstallationCommand(clientId, installationId, releaseId, new string('0', 64))));

        var waiting = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal((nameof(InstallationStatus.Pending), null), (waiting.Status, waiting.InstalledReleaseId));
        Assert.Empty(Assert.Single(await Scenario.GetManifestAsync(host, clientId)).Methods);
    }

    [Fact]
    public async Task InstallationOfAnotherClientIsNotFound()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, installationId) = await Scenario.InstalledPluginAsync(host);
        var release = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single();

        await AssertNotFoundAsync(new ConfirmInstallationCommand(Guid.NewGuid(), installationId, release.Id, release.Hash));
        await AssertNotFoundAsync(new ReportInstallationFailureCommand(Guid.NewGuid(), installationId, release.Id, "boom"));
        await AssertNotFoundAsync(new ChangeInstallationTargetCommand(installationId, Guid.NewGuid(), release.Id, Guid.NewGuid()));
        await AssertNotFoundAsync(new AcceptDocumentationCommand(installationId, Guid.NewGuid(), Guid.NewGuid()));
        await AssertNotFoundAsync(new ChangeInstallationSettingsCommand(installationId, Guid.NewGuid(), []));
        await AssertNotFoundAsync(new UninstallPluginCommand(installationId, Guid.NewGuid()));

        Assert.Equal(nameof(InstallationStatus.Installed), Assert.Single(await Scenario.GetInstallationsAsync(host, clientId)).Status);

        Task AssertNotFoundAsync<TCommand>(TCommand command) where TCommand : ICommand
        {
            return Assert.ThrowsAsync<EntityNotFoundException>(() => host.ExecuteAsync(command));
        }
    }

    // a client registered a moment ago tries again, a panel never can
    [Fact]
    public async Task OnlyAPluginHostTheModuleKnowsInstalls()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var clientId = Guid.NewGuid();
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin());

        await Assert.ThrowsAsync<ClientNotYetRegisteredException>(() => Scenario.InstallAsync(host, clientId, pluginId));

        await host.EventBus.PublishAsync(new ClientRegisteredIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, Guid.NewGuid(), ClientKinds.Basic, "Panel"));
        await host.WaitForEmptyQueuesAsync();

        await AssertBrokenAsync<SubscriberMustHostPluginsRule>(() => Scenario.InstallAsync(host, clientId, pluginId));
        Assert.Empty(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Empty(await GetInstallableAsync(host, pluginId, clientId));
    }

    [Fact]
    public async Task FailureReportMakesTheInstallationFailed()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, userId, "Music", Scenario.Sample("Music"));
        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);
        var releaseId = (await Scenario.GetPluginAsync(host, pluginId)).CurrentReleaseId;

        await host.ExecuteAsync(new ReportInstallationFailureCommand(clientId, installationId, releaseId, "no disk space"));

        var failed = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal(nameof(InstallationStatus.Failed), failed.Status);
        Assert.Equal("no disk space", failed.FailureReason);
    }
}
