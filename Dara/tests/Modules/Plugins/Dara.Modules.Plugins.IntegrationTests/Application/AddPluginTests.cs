using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Plugins.Commands;
using Dara.Modules.Plugins.Application.Plugins.Commands.AddPlugin;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Application.Plugins.Queries.GetPlugins;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Microsoft.EntityFrameworkCore;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// a plugin enters a server with the first release read from its file
public class AddPluginTests
{
    private static Task<int> CountPluginsAsync(PluginsModuleHost host)
    {
        return host.ReadAsync(rm => rm.Query<Plugin>().CountAsync(Scenario.Token));
    }

    [Fact]
    public async Task LightsPluginShowsItsMethodsAndItsFileOpensByHash()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var userId = Guid.NewGuid();
        var bytes = Scenario.Sample("Lights");

        var pluginId = await Scenario.AddPluginAsync(host, userId, "Lights", bytes,
            new MethodDocumentationInput("Lights.Switch", "Turns a light on or off", []));

        var plugin = await Scenario.GetPluginAsync(host, pluginId);
        Assert.Equal("Lights", plugin.Name);
        Assert.Equal((host.DefaultServer.Id.Value, userId), (plugin.ServerId, plugin.OwnerId));
        Assert.Equal(["Lights.GetLights", "Lights.SetBrightness", "Lights.SetColor", "Lights.Switch"], plugin.Methods.Select(m => m.MethodKey).Order());
        Assert.Equal("Turns a light on or off", plugin.Methods.Single(m => m.MethodKey == "Lights.Switch").Description);
        var release = Assert.Single(plugin.Releases);
        Assert.Equal(plugin.CurrentReleaseId, release.Id);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), release.Hash);

        await using var file = host.OpenFile(release.Hash);
        Assert.NotNull(file);
        using var copy = new MemoryStream();
        await file.CopyToAsync(copy, Scenario.Token);
        Assert.Equal(bytes, copy.ToArray());

        var summary = Assert.Single(await host.QueryAsync<GetPluginsQuery, List<PluginSummaryDto>>(new GetPluginsQuery([pluginId], null, null)));
        Assert.Equal((release.Id, release.UploadedAt), (summary.CurrentReleaseId, summary.CurrentReleaseUploadedAt));
    }

    [Fact]
    public async Task RejectedFileThrowsWithProblemsAndSavesNothing()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var bytes = Scenario.Plugin(members: "public class Files { public void Save(string a) { } public void Save(string a, int b) { } }");

        var exception = await Assert.ThrowsAsync<PluginAssemblyRejectedException>(() => Scenario.AddPluginAsync(host, Guid.NewGuid(), "Files", bytes));

        Assert.Contains(exception.Problems, p => p.StartsWith("Files.Save: overloads"));
        Assert.Equal(0, await CountPluginsAsync(host));
        Assert.Empty(host.Files.Keys);
    }

    [Fact]
    public async Task SecondPluginOfAnOwnerWithTheSameNameIsRefusedAndNotSaved()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var userId = Guid.NewGuid();
        await Scenario.AddPluginAsync(host, userId, "Lights", Scenario.Sample("Lights"));

        await AssertBrokenAsync<PluginNameMustBeUniqueOnServerRule>(() => Scenario.AddPluginAsync(host, userId, "Lights", Scenario.Sample("Music")));

        Assert.Equal(1, await CountPluginsAsync(host));
    }

    [Fact]
    public async Task NameOfAPluginOfAnotherOwnerIsFree()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Lights", Scenario.Sample("Lights"));

        await Scenario.AddPluginAsync(host, Guid.NewGuid(), "Lights", Scenario.Sample("Lights"));

        Assert.Equal(2, await CountPluginsAsync(host));
    }

    [Fact]
    public async Task ServerTypeWithoutHandlerFailsTheUploadAndSavesNothing()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var userId = Guid.NewGuid();
        var other = FileStorageServer.Register(new FileStorageServerId(Guid.NewGuid()), new UserId(userId), "Elsewhere", "s3", "https://s3.example/dara", null);
        await host.AddServerAsync(other);

        var exception = await Assert.ThrowsAsync<UnknownFileStorageTypeException>(() => host.ExecuteAsync<AddPluginCommand, Guid>(
            new AddPluginCommand(other.Id.Value, userId, "Lights", null, Scenario.Sample("Lights"), null)));

        Assert.Equal("s3", exception.ServerTypeName);
        Assert.Equal(0, await CountPluginsAsync(host));
    }
}
