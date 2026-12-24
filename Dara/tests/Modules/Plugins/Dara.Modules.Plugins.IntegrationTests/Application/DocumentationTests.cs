using Dara.Modules.Plugins.Application.Installations.Commands.ChangeInstallationTarget;
using Dara.Modules.Plugins.Application.Plugins.Commands.ChangeDocumentation;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// what the model sees changed, so every installation shows it
public class DocumentationTests
{
    [Fact]
    public async Task ChangedDocumentationIsOfTheCurrentReleaseAndTheNextOneGetsACopy()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId) = await Scenario.RegisterAccountAsync(host);
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin());
        var installationId = await Scenario.InstallAsync(host, clientId, pluginId);

        await host.ExecuteAsync(new ChangeDocumentationCommand(pluginId,
        [
            new MethodDocumentation("Tools.Dim", "Dims the light", [new ParameterDocumentation("level", "How bright", IsConfigurable: true, IsHidden: true)])
        ]));

        // another account sees the edit after its consent
        var waiting = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Null(waiting.Methods.Single(m => m.MethodKey == "Tools.Dim").Description);
        await host.ExecuteAsync(new ChangeInstallationTargetCommand(installationId, clientId, waiting.Update!.ReleaseId, waiting.Update.DocumentationId));

        var dim = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId)).Methods.Single(m => m.MethodKey == "Tools.Dim");
        Assert.Equal("Dims the light", dim.Description);
        var level = Assert.Single(dim.Parameters);
        Assert.Equal(("How bright", true, true), (level.Description, level.IsConfigurable, level.IsHidden));

        // the installation of another account stays on the first release, so an edit of the second one does not reach it
        await Scenario.UploadReleaseAsync(host, pluginId, Scenario.Plugin("1.1.0"));
        Assert.Equal("Dims the light", (await Scenario.GetPluginAsync(host, pluginId)).Methods.Single(m => m.MethodKey == "Tools.Dim").Description);
        await host.ExecuteAsync(new ChangeDocumentationCommand(pluginId, []));

        Assert.All((await Scenario.GetPluginAsync(host, pluginId)).Methods, m => Assert.Null(m.Description));
        var installation = Assert.Single(await Scenario.GetInstallationsAsync(host, clientId));
        Assert.Equal("Dims the light", installation.Methods.Single(m => m.MethodKey == "Tools.Dim").Description);
    }
}
