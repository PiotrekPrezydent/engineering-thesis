using Dara.Modules.Identity.Integration.Clients;
using Dara.Modules.Plugins.Application.Installations.Commands.InstallPlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;
using Dara.Modules.Plugins.Domain.Subscribers.Rules;
using Dara.Testing;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// what leaves a client after the change that caused it was saved, by queued commands
public class CascadeTests
{
    private static Task WaitForNoInstallationsAsync(PluginsModuleHost host, Guid clientId)
    {
        return Eventually.WaitUntilAsync(
            async () => (await Scenario.GetInstallationsAsync(host, clientId)).Count == 0,
            "the installation is gone");
    }

    [Fact]
    public async Task RemovedPluginLeavesTheClient()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host);
        Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));

        await host.ExecuteAsync(new RemovePluginCommand(pluginId));

        await WaitForNoInstallationsAsync(host, clientId);
        Assert.True((await Scenario.GetPluginAsync(host, pluginId)).IsRemoved);
    }

    [Fact]
    public async Task RevokedClientLosesItsInstallations()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host);

        await host.EventBus.PublishAsync(Revoked(clientId, userId));

        await WaitForNoInstallationsAsync(host, clientId);
        await AssertBrokenAsync<SubscriberMustNotBeRevokedRule>(() => Scenario.InstallAsync(host, clientId, pluginId));
    }

    // the events of a client may come in another order than they happened
    [Fact]
    public async Task ClientRevokedBeforeItsRegistrationCameGetsNoPlugins()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = (Guid.NewGuid(), Guid.NewGuid());
        var pluginId = await Scenario.AddPluginAsync(host, userId, "Tools", Scenario.Plugin());

        await host.EventBus.PublishAsync(Revoked(clientId, userId));
        await host.WaitForEmptyQueuesAsync();
        await host.EventBus.PublishAsync(new ClientRegisteredIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, clientId, userId, ClientKinds.PluginHost, "Pc", false));
        await host.WaitForEmptyQueuesAsync();

        await AssertBrokenAsync<SubscriberMustNotBeRevokedRule>(() => Scenario.InstallAsync(host, clientId, pluginId));
    }

    // the cleanup of the parent removes the installations it finds, this one is saved after it
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InstallationSavedJustAfterItsPluginOrClientIsGoneIsRemoved(bool pluginRemoved)
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, userId, "Tools", Scenario.Plugin());

        await host.Root.SaveAfterAsync<InstallPluginCommandHandler, Guid>(
            handler => handler.HandleAsync(new InstallPluginCommand(clientId, pluginId)),
            async () =>
            {
                await (pluginRemoved ? host.ExecuteAsync(new RemovePluginCommand(pluginId)) : host.EventBus.PublishAsync(Revoked(clientId, userId)));
                await host.WaitForEmptyQueuesAsync();
            });
        await host.WaitForEmptyQueuesAsync();

        Assert.Empty(await Scenario.GetInstallationsAsync(host, clientId));
    }

    private static ClientRevokedIntegrationEvent Revoked(Guid clientId, Guid userId) =>
        new(Guid.NewGuid(), DateTime.UtcNow, clientId, userId, ClientKinds.PluginHost, Guid.NewGuid());
}
