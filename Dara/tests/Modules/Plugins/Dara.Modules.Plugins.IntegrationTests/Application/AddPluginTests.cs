using System.Security.Cryptography;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Plugins.GetCollectionPlugins;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Application.Releases;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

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

        await using var file = host.OpenFile(release.Hash);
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
        Assert.Null(host.OpenFile(Convert.ToHexStringLower(SHA256.HashData(bytes))));
        Assert.Empty(host.Files.Keys);
    }

    [Fact]
    public async Task DuplicateNameInACollectionThrows()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var collectionId = await Scenario.CreateCollectionAsync(host, Guid.NewGuid());
        await Scenario.AddPluginAsync(host, collectionId, "Lights", Scenario.Sample("Lights"));

        await Assert.ThrowsAsync<BusinessRuleValidationException>(() => Scenario.AddPluginAsync(host, collectionId, "Lights", Scenario.Sample("Music")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FileLiesInTheFolderOfItsCollectionOnTheDefaultServer(bool isDefault)
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var userId = Guid.NewGuid();
        var collectionId = await Scenario.CreateCollectionAsync(host, userId, isDefault: isDefault);
        var bytes = Scenario.Sample("Lights");

        var pluginId = await Scenario.AddPluginAsync(host, collectionId, "Lights", bytes);

        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var folder = isDefault ? $"server/{collectionId}" : $"users/{userId}/{collectionId}";
        Assert.Equal([$"{host.DefaultServer.Url}/{folder}/{pluginId}/{hash}.dll"], host.Files.Keys);
    }

    [Fact]
    public async Task ServerTypeWithoutHandlerFailsTheUploadAndSavesNothing()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var collectionId = await Scenario.CreateCollectionAsync(host, Guid.NewGuid());
        var other = FileStorageServer.Create("Elsewhere", "s3", "https://s3.example/dara", null, isDefault: false);
        await host.AddServerAsync(other);
        await host.MoveCollectionToServerAsync(collectionId, other.Id);

        var exception = await Assert.ThrowsAsync<UnknownFileStorageTypeException>(() => Scenario.AddPluginAsync(host, collectionId, "Lights", Scenario.Sample("Lights")));
        Assert.Equal("s3", exception.TypeName);
        Assert.Empty(await GetSummariesAsync(host, collectionId));
    }
}
