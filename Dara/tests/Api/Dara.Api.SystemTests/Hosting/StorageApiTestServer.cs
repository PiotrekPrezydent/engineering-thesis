using System.Security.Cryptography;
using System.Text.Json;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Modules.Plugins.Infrastructure.Files;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using StorageProgram = Dara.Storage.Api.Program;

namespace Dara.Api.SystemTests.Hosting;

// Dara.Storage.Api in the process of the test on a temporary folder with a key of this run; the default file storage
// server of the test hosts points at it, so uploads and downloads of plugin files go through its http api
public sealed class StorageApiTestServer : IAsyncDisposable
{
    private readonly WebApplicationFactory<StorageProgram> _factory;

    public string Root { get; } = Path.Combine(Path.GetTempPath(), "system-tests-storage-" + Guid.NewGuid().ToString("N"));

    private string ApiKey { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    public DaraStorageFileStorageHandler Handler { get; }

    // the bucket of the plugin files, the host name does not matter to the in-memory server
    public FileStorageServer DefaultServer { get; }

    public StorageApiTestServer()
    {
        _factory = new WebApplicationFactory<StorageProgram>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Storage:Root", Root);
            builder.UseSetting("Storage:ApiKeys:0", ApiKey);
        });
        Handler = new DaraStorageFileStorageHandler(new HttpClient(_factory.Server.CreateHandler()));
        DefaultServer = FileStorageServer.Create("Dara storage", DaraStorageFileStorageHandler.Type, "http://storage.test/dara-plugins",
            JsonSerializer.Serialize(new { apiKey = ApiKey }), isDefault: true);
    }

    // the file on the disk of the storage api for a key of the bucket
    public string PathOf(string key) => Path.Combine(Root, "dara-plugins", key.Replace('/', Path.DirectorySeparatorChar));

    // the release files the storage api keeps, as keys of the bucket
    public IReadOnlyList<string> Keys()
    {
        var bucket = Path.Combine(Root, "dara-plugins");
        return Directory.Exists(bucket)
            ? Directory.GetFiles(bucket, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(bucket, f).Replace(Path.DirectorySeparatorChar, '/')).ToList()
            : [];
    }

    // the default server in the database of plugins, as Dara.MigrationService adds it
    public async Task AddDefaultServerAsync(PluginsCompositionRoot root)
    {
        await using var scope = root.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PluginsContext>();
        context.FileStorageServers.Add(DefaultServer);
        await context.SaveChangesAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();

        if (Directory.Exists(Root))
            Directory.Delete(Root, recursive: true);
    }
}
