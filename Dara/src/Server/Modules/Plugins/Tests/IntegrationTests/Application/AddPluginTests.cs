using System.Security.Cryptography;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Plugins.Application.Plugins.GetCollectionPlugins;
using Dara.Server.Modules.Plugins.Application.Releases;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// a plugin enters a collection with the first release read from its file
public class AddPluginTests
{
    private static Task<IReadOnlyList<PluginSummaryDto>> GetSummariesAsync(PluginsModuleHost host, Guid collectionId)
    {
        return host.QueryAsync<GetCollectionPluginsQuery, IReadOnlyList<PluginSummaryDto>>(new GetCollectionPluginsQuery(collectionId));
    }

    [Fact]
    public async Task LightsPluginShowsDescribedFunctionsVersionAndItsFileOpensByHash()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (userId, _) = await Scenario.RegisterAccountAsync(host);
        var collectionId = await Scenario.CreateCollectionAsync(host, userId);
        var bytes = Scenario.Sample("Lights");

        var pluginId = await Scenario.AddPluginAsync(host, collectionId, "Lights", bytes);

        var plugin = await Scenario.GetPluginAsync(host, pluginId);
        Assert.Equal("Lights", plugin.Name);
        Assert.Equal(collectionId, plugin.CollectionId);
        Assert.Equal(["Lights.SetBrightness", "Lights.SetColor", "Lights.Switch"], plugin.Functions.Select(f => f.Name).Order());
        Assert.All(plugin.Functions, f => Assert.False(string.IsNullOrWhiteSpace(f.Description)));
        Assert.All(plugin.Functions.SelectMany(f => f.Parameters), p => Assert.False(string.IsNullOrWhiteSpace(p.Description)));
        var release = Assert.Single(plugin.Releases);
        Assert.Equal(plugin.CurrentReleaseId, release.Id);
        Assert.Equal("1.0.0", release.Version);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), release.Hash);

        await using var file = await host.OpenFileAsync(release.Hash);
        Assert.NotNull(file);
        using var copy = new MemoryStream();
        await file.CopyToAsync(copy, Scenario.Token);
        Assert.Equal(bytes, copy.ToArray());

        var summary = Assert.Single(await GetSummariesAsync(host, collectionId));
        Assert.Equal("1.0.0", summary.CurrentVersion);
    }

    [Fact]
    public async Task RejectedFileThrowsWithProblemsAndSavesNothing()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var collectionId = await Scenario.CreateCollectionAsync(host, Guid.NewGuid());
        var bytes = Scenario.Plugin(members: "public class Files { public void Save(string a) { } public void Save(string a, int b) { } }");

        var exception = await Assert.ThrowsAsync<PluginAssemblyRejectedException>(() => Scenario.AddPluginAsync(host, collectionId, "Files", bytes));

        Assert.Contains(exception.Problems, p => p.StartsWith("Files.Save: overloads"));
        Assert.Empty(await GetSummariesAsync(host, collectionId));
        Assert.Null(await host.OpenFileAsync(Convert.ToHexStringLower(SHA256.HashData(bytes))));
    }

    [Fact]
    public async Task DuplicateNameInACollectionThrows()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var collectionId = await Scenario.CreateCollectionAsync(host, Guid.NewGuid());
        await Scenario.AddPluginAsync(host, collectionId, "Lights", Scenario.Sample("Lights"));

        await Assert.ThrowsAsync<BuisnessRuleValidationException>(() => Scenario.AddPluginAsync(host, collectionId, "Lights", Scenario.Sample("Music")));
    }
}
