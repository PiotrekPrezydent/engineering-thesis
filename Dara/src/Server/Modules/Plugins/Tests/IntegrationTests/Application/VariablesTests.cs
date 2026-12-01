using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Application.Installations.ResetInstallationVariable;
using Dara.Server.Modules.Plugins.Application.Installations.SetInstallationVariable;
using Dara.Server.Modules.Plugins.Application.Plugins.BindParameter;
using Dara.Server.Modules.Plugins.Application.Plugins.DefineVariable;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// settings of a plugin: defined and bound by the author, changed by the user per client
public class VariablesTests
{
    [Fact]
    public async Task VariableIsDefinedBoundAndSetPerInstallation()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, pluginId, installationId) = await Scenario.InstalledPluginAsync(host);

        var variableId = await host.ExecuteAsync<DefineVariableCommand, Guid>(new DefineVariableCommand(pluginId, "level", new IntegerType(), "3"));
        await host.ExecuteAsync(new BindParameterCommand(pluginId, "Tools.Dim", "level", variableId, BindingMode.Preset));
        // the binding republishes the installation, the commands below would race that cascade
        await host.WaitForCascadesAsync();

        var plugin = await Scenario.GetPluginAsync(host, pluginId);
        var variable = Assert.Single(plugin.Variables);
        Assert.Equal(("level", "3"), (variable.Key, variable.DefaultJson));
        var binding = plugin.Functions.Single(f => f.Name == "Tools.Dim").Parameters.Single().Binding;
        Assert.Equal(new(variableId, BindingMode.Preset), binding);

        var byDefault = Assert.Single((await Scenario.GetInstallationsAsync(host, clientId)).Single().Variables);
        Assert.Equal(("3", true), (byDefault.ValueJson, byDefault.IsDefault));

        await Assert.ThrowsAsync<BuisnessRuleValidationException>(
            () => host.ExecuteAsync(new SetInstallationVariableCommand(installationId, variableId, "\"text\"")));

        await host.ExecuteAsync(new SetInstallationVariableCommand(installationId, variableId, "7"));
        var changed = Assert.Single((await Scenario.GetInstallationsAsync(host, clientId)).Single().Variables);
        Assert.Equal(("7", false), (changed.ValueJson, changed.IsDefault));

        await host.ExecuteAsync(new ResetInstallationVariableCommand(installationId, variableId));
        var reset = Assert.Single((await Scenario.GetInstallationsAsync(host, clientId)).Single().Variables);
        Assert.Equal(("3", true), (reset.ValueJson, reset.IsDefault));
    }
}
