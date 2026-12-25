using Dara.Modules.Plugins.Application.Plugins.Commands.ChangePlugin;
using Dara.Modules.Plugins.Application.Plugins.Commands.RemovePlugin;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugins;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Testing;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// the name and the description under which an account finds a plugin
public class PluginDetailsTests
{
    [Fact]
    public async Task OnlyTheGivenDetailsChange()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var pluginId = await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Tools", Scenario.Plugin());

        await host.ExecuteAsync(new ChangePluginCommand(pluginId, null, "Everything for the workshop"));
        Assert.Equal(("Tools", "Everything for the workshop"), await GetDetailsAsync(host, pluginId));

        await host.ExecuteAsync(new ChangePluginCommand(pluginId, "Workshop", null));
        Assert.Equal(("Workshop", "Everything for the workshop"), await GetDetailsAsync(host, pluginId));

        await host.ExecuteAsync(new ChangePluginCommand(pluginId, null, ""));
        Assert.Equal(("Workshop", null), await GetDetailsAsync(host, pluginId));
    }

    [Fact]
    public async Task NameOfAnotherPluginIsRefused()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var owner = Guid.NewGuid();
        await Scenario.AddPluginAsync(host, owner, "Tools", Scenario.Plugin());
        var pluginId = await Scenario.AddPluginAsync(host, owner, "Other", Scenario.Plugin("2.0.0"));

        await BusinessRuleAssert.AssertBrokenAsync<PluginNameMustBeUniqueOnServerRule>(
            () => host.ExecuteAsync(new ChangePluginCommand(pluginId, "TOOLS", "Taken")));

        Assert.Equal(("Other", null), await GetDetailsAsync(host, pluginId));
    }

    [Fact]
    public async Task RemovedPluginLeavesTheList()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var owner = Guid.NewGuid();
        var tools = await Scenario.AddPluginAsync(host, owner, "Tools", Scenario.Plugin());
        var other = await Scenario.AddPluginAsync(host, owner, "Other", Scenario.Plugin("2.0.0"));
        Assert.Equal(["Other", "Tools"], await GetNamesAsync(host, tools, other));

        await host.ExecuteAsync(new RemovePluginCommand(tools));

        Assert.Equal(["Other"], await GetNamesAsync(host, tools, other));
    }

    private static async Task<(string Name, string? Description)> GetDetailsAsync(PluginsModuleHost host, Guid pluginId)
    {
        var plugin = await Scenario.GetPluginAsync(host, pluginId);
        return (plugin.Name, plugin.Description);
    }

    private static async Task<IEnumerable<string>> GetNamesAsync(PluginsModuleHost host, params Guid[] ids)
    {
        return (await host.QueryAsync<GetPluginsQuery, List<PluginSummaryDto>>(new GetPluginsQuery(ids, null, null))).Select(p => p.Name);
    }
}
