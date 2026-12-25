using Dara.Modules.Plugins.Application.Installations.Commands.ChangeInstallationTarget;
using Dara.Modules.Plugins.Application.Installations.Queries.Dtos;
using Dara.Modules.Plugins.Application.Plugins.Commands.ChangeDocumentation;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Integration.Installations;
using Dara.Testing;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// the descriptions of a plugin go to the model of everybody who installed it, so its author changes them only on own devices;
// every other account agrees to the exact text it was shown
public class DocumentationConsentTests
{
    [Fact]
    public async Task InstallationOfTheAuthorGetsTheNewDescriptionsAtOnce()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, pluginId, _) = await Scenario.InstalledPluginAsync(host, Scenario.Plugin(), Describe("First"));

        await host.ExecuteAsync(new ChangeDocumentationCommand(pluginId, [Describe("Second")]));
        await host.WaitForEmptyQueuesAsync();

        var installation = await GetInstallationAsync(host, clientId);
        Assert.Equal(("Second", null), (DescriptionOf(installation.Methods), installation.Update));
        Assert.Equal("Second", DescriptionForTheModel(host, installation.Id));
    }

    [Fact]
    public async Task AnotherAccountKeepsTheDescriptionsItAcceptedUntilItsConsent()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (clientId, pluginId) = await InstallForAnotherAccountAsync(host);

        await host.ExecuteAsync(new ChangeDocumentationCommand(pluginId, [Describe("Second")]));
        await host.WaitForEmptyQueuesAsync();

        var waiting = await GetInstallationAsync(host, clientId);
        Assert.Equal(("First", "Second"), (DescriptionOf(waiting.Methods), DescriptionOf(waiting.Update!.Methods)));
        Assert.Equal("First", DescriptionForTheModel(host, waiting.Id));

        await AcceptAsync(host, waiting, waiting.Update.DocumentationId);
        await host.WaitForEmptyQueuesAsync();

        var accepted = await GetInstallationAsync(host, clientId);
        Assert.Equal(("Second", null), (DescriptionOf(accepted.Methods), accepted.Update));
        Assert.Equal("Second", DescriptionForTheModel(host, waiting.Id));
    }

    [Fact]
    public async Task ConsentCoversOnlyTheShownDescriptions()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (clientId, pluginId) = await InstallForAnotherAccountAsync(host);
        await host.ExecuteAsync(new ChangeDocumentationCommand(pluginId, [Describe("Second")]));
        var shown = await GetInstallationAsync(host, clientId);

        // the author writes again while the person reads
        await host.ExecuteAsync(new ChangeDocumentationCommand(pluginId, [Describe("Third")]));
        await AcceptAsync(host, shown, shown.Update!.DocumentationId);
        await host.WaitForEmptyQueuesAsync();

        var installation = await GetInstallationAsync(host, clientId);
        Assert.Equal(("Second", "Third"), (DescriptionOf(installation.Methods), DescriptionOf(installation.Update!.Methods)));
        Assert.Equal("Second", DescriptionForTheModel(host, installation.Id));
    }

    [Fact]
    public async Task ConsentToDescriptionsOfAnotherReleaseIsRefused()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (clientId, pluginId) = await InstallForAnotherAccountAsync(host);
        var firstDocumentationId = (await Scenario.GetPluginAsync(host, pluginId)).Releases.Single().DocumentationId;
        await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("2.0.0"));
        var before = await GetInstallationAsync(host, clientId);

        await BusinessRuleAssert.AssertBrokenAsync<DocumentationMustBelongToReleaseRule>(() => AcceptAsync(host, before, firstDocumentationId));

        Assert.Equal(before.TargetReleaseId, (await GetInstallationAsync(host, clientId)).TargetReleaseId);
    }

    private static MethodDocumentation Describe(string description) => new("Tools.Run", description, []);

    private static async Task<(Guid ClientId, Guid PluginId)> InstallForAnotherAccountAsync(PluginsModuleHost host)
    {
        var (_, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin(), Describe("First"));
        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);
        await Scenario.ConfirmCurrentReleaseAsync(host, clientId, installationId, pluginId);
        return (clientId, pluginId);
    }

    private static Task AcceptAsync(PluginsModuleHost host, InstallationDto shown, Guid documentationId)
    {
        return host.ExecuteAsync(new ChangeInstallationTargetCommand(shown.Id, shown.SubscriberId, shown.Update!.ReleaseId, documentationId));
    }

    private static async Task<InstallationDto> GetInstallationAsync(PluginsModuleHost host, Guid clientId)
    {
        return Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
    }

    private static string? DescriptionOf(IReadOnlyList<MethodDto> methods)
    {
        return methods.Single(m => m.MethodKey == "Tools.Run").Description;
    }

    // the last state other modules got
    private static string? DescriptionForTheModel(PluginsModuleHost host, Guid installationId)
    {
        return host.Published.Of<InstalledPluginFunctionsChangedIntegrationEvent>().Where(e => e.PluginInstallationId == installationId).MaxBy(e => e.SourceSequence)!
            .Functions.Single(f => f.MethodKey == "Tools.Run").Description;
    }
}
