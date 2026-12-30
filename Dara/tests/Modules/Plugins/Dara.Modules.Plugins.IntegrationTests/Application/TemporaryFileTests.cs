using System.Security.Cryptography;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetReleaseFile;

namespace Dara.Modules.Plugins.IntegrationTests.Application;

// the temporary folder belongs to the whole process, so these tests run alone and get an empty one
[CollectionDefinition(nameof(TemporaryFileTests), DisableParallelization = true)]
public sealed class TemporaryFileTestsCollection;

// a downloaded file is copied to the disk only while somebody reads it
[Collection(nameof(TemporaryFileTests))]
public sealed class TemporaryFileTests : IDisposable
{
    // the name of the variable on windows and on the other systems
    private static readonly string Variable = OperatingSystem.IsWindows() ? "TMP" : "TMPDIR";

    private readonly string? _before = Environment.GetEnvironmentVariable(Variable);
    private readonly string _folder = Directory.CreateTempSubdirectory("dara-tests-").FullName;

    public TemporaryFileTests()
    {
        Environment.SetEnvironmentVariable(Variable, _folder);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(Variable, _before);
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task TemporaryFileGoesWhenTheDownloadEnds()
    {
        var assembly = Scenario.Plugin();
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, _) = await Scenario.InstalledPluginAsync(host, assembly);

        var file = await OpenAsync(host, clientId, assembly);
        Assert.NotNull(file);
        Assert.Single(Directory.GetFiles(_folder));

        await file.DisposeAsync();
        Assert.Empty(Directory.GetFiles(_folder));
    }

    // checked at once: a copy nobody closed would go away later, with its finalizer
    [Fact]
    public async Task TemporaryFileGoesWhenTheDownloadFails()
    {
        var assembly = Scenario.Plugin();
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var (_, clientId, _, _) = await Scenario.InstalledPluginAsync(host, assembly);
        host.Files.Replace(Hash(assembly), [1, 2, 3]);

        await Assert.ThrowsAsync<ReleaseFileMismatchException>(() => OpenAsync(host, clientId, assembly));

        Assert.Empty(Directory.GetFiles(_folder));
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static Task<Stream?> OpenAsync(PluginsModuleHost host, Guid clientId, byte[] assembly)
    {
        return host.QueryAsync<GetReleaseFileQuery, Stream?>(new GetReleaseFileQuery(clientId, Hash(assembly)));
    }
}
