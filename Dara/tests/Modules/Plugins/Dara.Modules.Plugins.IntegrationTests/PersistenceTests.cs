using Dara.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginCollections;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Types;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Modules.Plugins.Infrastructure.ClientPluginRegistries;
using Dara.Modules.Plugins.Infrastructure.CollectionSubscribers;
using Dara.Modules.Plugins.Infrastructure.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure.PluginCollections;
using Dara.Modules.Plugins.Infrastructure.PluginInstallations;
using Dara.Modules.Plugins.Infrastructure.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.IntegrationTests;

// the five aggregates through their repositories and a fresh context each time, like separate requests
public class PersistenceTests
{
    private static readonly StringType Text = new();

    private static readonly FunctionSignature Save = new("Dara.Samples.Files", "Save",
    [
        new("path", Text with { Pattern = "^[a-z/]+$", MaxLength = 50 }, true, null),
        new("mode", Text with { Enum = ["Append", "Replace"], IsNullable = true }, false, "\"Replace\""),
        new("size", new IntegerType { Minimum = 0, Maximum = 10 }, false, "5")
    ], new ObjectType([new("written", new NumberType { Minimum = 0.5m }, true), new("tags", new ArrayType(Text), false)])
    {
        AdditionalProperties = new BooleanType()
    });

    private static readonly FunctionSignature Delete = new("Dara.Samples.Files", "Delete", [new("path", Text, true, null)], null);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly string _database = Guid.NewGuid().ToString();

    private PluginsContext Context()
    {
        return new PluginsContext(new DbContextOptionsBuilder<PluginsContext>().UseInMemoryDatabase(_database).Options);
    }

    private static AssemblyContents Contents(char hash, params FunctionSignature[] functions)
    {
        return new AssemblyContents(new string(hash, 64), "1.0.0", functions, [new("Files.Save", "Saves a file", [new("path", "Where")])]);
    }

    private async Task<(PluginCollection Collection, Plugin Plugin)> SavePluginAsync()
    {
        var server = FileStorageServer.Create("Test storage", "memory", "http://memory.test/dara-plugins", null, isDefault: true);
        var collection = PluginCollection.Create(new UserId(Guid.NewGuid()), "Home", null, server, isDefault: true);
        var plugin = collection.AddPlugin([], "Files", Contents('a', Save, Delete));
        var size = plugin.DefineVariable("size", new IntegerType { Minimum = 1, Maximum = 5 }, "3");
        plugin.BindParameter("Files.Save", "size", size, BindingMode.Preset);

        await using var context = Context();
        await new FileStorageServerRepository(context).AddAsync(server);
        await new PluginCollectionRepository(context).AddAsync(collection);
        await new PluginRepository(context).AddAsync(plugin);
        await context.SaveChangesAsync(Token);

        return (collection, plugin);
    }

    [Fact]
    public async Task PluginKeepsReleasesSignaturesDocumentationAndVariables()
    {
        var (collection, saved) = await SavePluginAsync();

        await using var context = Context();
        var plugin = await new PluginRepository(context).GetByIdAsync(saved.Id);

        Assert.Equal(collection.Id, plugin.CollectionId);
        Assert.Equal(saved.CurrentReleaseId, plugin.CurrentRelease.Id);
        var save = plugin.CurrentRelease.FindFunction("Files.Save")!;
        Assert.Equal(Save.Parameters.Select(p => (p.Name, p.IsRequired, p.DefaultJson)), save.Parameters.Select(p => (p.Name, p.IsRequired, p.DefaultJson)));
        Assert.Equal(Save.Parameters[0].Type, save.Parameters[0].Type);
        Assert.Equal(Save.Parameters[2].Type, save.Parameters[2].Type);
        Assert.Equal(new NumberType { Minimum = 0.5m }, ((ObjectType)save.Returns!).Find("written")!.Type);
        var returns = Assert.IsType<ObjectType>(save.Returns);
        Assert.IsType<BooleanType>(returns.AdditionalProperties);
        Assert.IsType<ArrayType>(returns.Find("tags")!.Type);
        Assert.Equal(["Append", "Replace"], Assert.IsType<StringType>(save.FindParameter("mode")!.Type).Enum!);
        Assert.Null(plugin.CurrentRelease.FindFunction("Files.Delete")!.Returns);

        var documentation = plugin.FindDocumentation("Files.Save")!;
        Assert.Equal("Saves a file", documentation.Description);
        Assert.Equal("Where", documentation.FindParameter("path")!.Description);
        var variable = Assert.Single(plugin.Variables);
        Assert.Equal(new ParameterBinding(variable.Id, BindingMode.Preset), documentation.FindParameter("size")!.Binding);
        Assert.Equal(new IntegerType { Minimum = 1, Maximum = 5 }, variable.Type);
        Assert.Equal("3", variable.DefaultJson);
    }

    [Fact]
    public async Task ChangesOfPluginAreSaved()
    {
        var (_, saved) = await SavePluginAsync();

        await using (var context = Context())
        {
            var plugin = await new PluginRepository(context).GetByIdAsync(saved.Id);
            plugin.DescribeParameter("Files.Save", "path", "Folder and name");
            plugin.UnbindParameter("Files.Save", "size");
            plugin.UploadRelease(await new PluginCollectionRepository(context).GetByIdAsync(plugin.CollectionId), Contents('b', Save));
            plugin.SetAutoUpdatePolicy(true);
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context())
        {
            var plugin = await new PluginRepository(context).GetByIdAsync(saved.Id);

            Assert.Equal(2, plugin.Releases.Count);
            Assert.Equal(new string('b', 64), plugin.CurrentRelease.Hash);
            Assert.True(plugin.AllowsAutoUpdate);
            var documentation = plugin.FindDocumentation("Files.Save")!;
            Assert.Equal("Folder and name", documentation.FindParameter("path")!.Description);
            Assert.Null(documentation.FindParameter("size")!.Binding);
            Assert.Single(await new PluginRepository(context).GetByCollectionAsync(plugin.CollectionId));
        }
    }

    [Fact]
    public async Task DefaultCollectionsAndSubscriptionsAreFound()
    {
        var (collection, _) = await SavePluginAsync();
        var user = new UserId(Guid.NewGuid());

        await using (var context = Context())
        {
            var defaults = await new PluginCollectionRepository(context).GetDefaultAsync();
            await new CollectionSubscriberRepository(context).AddAsync(CollectionSubscriber.Create(user, defaults.Select(c => c.Id).ToList()));
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context())
        {
            var subscriber = await new CollectionSubscriberRepository(context).GetByIdAsync(user);
            Assert.True(subscriber.IsSubscribed(collection.Id));

            subscriber.Unsubscribe(collection.Id);
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context())
        {
            Assert.Empty((await new CollectionSubscriberRepository(context).GetByIdAsync(user)).Subscriptions);
        }
    }

    [Fact]
    public async Task RegistryAndInstallationAreSavedTogetherAndRemovedTogether()
    {
        var (collection, plugin) = await SavePluginAsync();
        var owner = CollectionSubscriber.Create(new UserId(Guid.NewGuid()), [collection.Id]);
        var clientId = new ClientId(Guid.NewGuid());

        await using (var context = Context())
        {
            var registry = ClientPluginRegistry.Create(clientId, owner.Id);
            var installation = registry.AddPlugin(plugin, owner);
            await new ClientPluginRegistryRepository(context).AddAsync(registry);
            await new PluginInstallationRepository(context).AddAsync(installation);
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context())
        {
            Assert.Equal(clientId, Assert.Single(await new ClientPluginRegistryRepository(context).GetWithPluginAsync(plugin.Id)).Id);
            Assert.Single(await new ClientPluginRegistryRepository(context).GetByOwnerAsync(owner.Id));
            var installation = await new PluginInstallationRepository(context).GetByClientAndPluginAsync(clientId, plugin.Id);
            Assert.Equal(InstallationStatus.Pending, installation!.Status);
        }

        await using (var context = Context())
        {
            var registries = new ClientPluginRegistryRepository(context);
            var installations = new PluginInstallationRepository(context);
            var registry = await registries.GetByIdAsync(clientId);

            foreach (var removed in registry.RemovePlugin(plugin.Id, await installations.GetByClientAsync(clientId)))
            {
                installations.Remove(removed);
            }

            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context())
        {
            Assert.Empty((await new ClientPluginRegistryRepository(context).GetByIdAsync(clientId)).Plugins);
            Assert.Empty(await new PluginInstallationRepository(context).GetByClientAsync(clientId));
            Assert.Empty(await new ClientPluginRegistryRepository(context).GetWithPluginAsync(plugin.Id));
        }
    }

    [Fact]
    public async Task InstallationKeepsFunctionIdsVariableValuesAndVersion()
    {
        var (collection, plugin) = await SavePluginAsync();
        var owner = CollectionSubscriber.Create(new UserId(Guid.NewGuid()), [collection.Id]);
        var installation = ClientPluginRegistry.Create(new ClientId(Guid.NewGuid()), owner.Id).AddPlugin(plugin, owner);
        var variableId = plugin.Variables.Single().Id;

        await using (var context = Context())
        {
            await new PluginInstallationRepository(context).AddAsync(installation);
            await context.SaveChangesAsync(Token);
        }

        InstallationFunctionId saveId;
        await using (var context = Context())
        {
            var loaded = await new PluginInstallationRepository(context).GetByIdAsync(installation.Id);
            loaded.ConfirmInstalled(plugin, loaded.TargetReleaseId, new string('a', 64));
            loaded.Enable();
            loaded.EnableFunction("Files.Save");
            loaded.SetVariable(plugin, variableId, "4");
            saveId = loaded.Functions.Single(f => f.FunctionName == "Files.Save").Id;
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context())
        {
            var loaded = await new PluginInstallationRepository(context).GetByIdAsync(installation.Id);

            Assert.Equal(InstallationStatus.Installed, loaded.Status);
            Assert.Equal(5, loaded.Version);
            Assert.Equal(saveId, Assert.Single(loaded.GetAvailableFunctions()).Id);
            Assert.Equal(new VariableValue(variableId, "4"), Assert.Single(loaded.VariableValues));
        }
    }

    [Fact]
    public async Task OlderCopyOfInstallationCannotOverwriteNewerVersion()
    {
        var (collection, plugin) = await SavePluginAsync();
        var owner = CollectionSubscriber.Create(new UserId(Guid.NewGuid()), [collection.Id]);
        var installation = ClientPluginRegistry.Create(new ClientId(Guid.NewGuid()), owner.Id).AddPlugin(plugin, owner);
        await using (var context = Context())
        {
            await new PluginInstallationRepository(context).AddAsync(installation);
            await context.SaveChangesAsync(Token);
        }

        await using var first = Context();
        await using var second = Context();
        var firstCopy = await new PluginInstallationRepository(first).GetByIdAsync(installation.Id);
        var secondCopy = await new PluginInstallationRepository(second).GetByIdAsync(installation.Id);

        firstCopy.Republish();
        await first.SaveChangesAsync(Token);
        secondCopy.ReportFailure(secondCopy.TargetReleaseId, "late");

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Token));
    }

    [Fact]
    public async Task FileStorageServerAndPlacesOfFilesAreSaved()
    {
        var (collection, saved) = await SavePluginAsync();

        await using (var context = Context())
        {
            var release = (await new PluginRepository(context).GetByIdAsync(saved.Id)).CurrentRelease;
            release.MarkValidated(new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc));
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context())
        {
            var server = await new FileStorageServerRepository(context).GetDefaultAsync();
            Assert.Equal(("Test storage", "memory", "http://memory.test/dara-plugins", "{}"), (server.Name, server.TypeName, server.Url, server.AuthConfig));

            var loaded = await new PluginCollectionRepository(context).GetByIdAsync(collection.Id);
            Assert.Equal((server.Id, $"server/{collection.Id.Value}"), (loaded.FileStorageServerId, loaded.ContainerPath));

            var release = (await new PluginRepository(context).GetByIdAsync(saved.Id)).CurrentRelease;
            Assert.Equal(server.Id, release.FileStorageServerId);
            Assert.Equal(loaded.ContainerPath, release.ContainerPath);
            Assert.Equal($"{saved.Id.Value}/{new string('a', 64)}.dll", release.RemoteFileName);
            Assert.Equal(new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc), release.LastValidatedAt);
        }
    }
}
