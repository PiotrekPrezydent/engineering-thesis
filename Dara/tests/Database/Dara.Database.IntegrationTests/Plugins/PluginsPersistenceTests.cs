using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;
using Dara.Modules.Plugins.Domain.Subscribers;
using Dara.Modules.Plugins.Domain.Types;
using Dara.Modules.Plugins.Infrastructure.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Dara.Modules.Plugins.Infrastructure.PluginInstallations;
using Dara.Modules.Plugins.Infrastructure.Plugins;
using Dara.Modules.Plugins.Infrastructure.Subscribers;
using static Dara.Testing.TestTime;

namespace Dara.Database.IntegrationTests.Plugins;

// the aggregates through their repositories and a fresh context each time, like separate requests
public class PluginsPersistenceTests(LocalDbInstance sqlServer)
{
    private static readonly StringType Text = new();

    private static readonly MethodSignature Save = new("Dara.Samples.Files", "Save",
    [
        new("path", Text with { Pattern = "^[a-z/]+$", MaxLength = 50 }, true, null),
        new("mode", Text with { Enum = ["Append", "Replace"], IsNullable = true }, false, "\"Replace\""),
        new("size", new IntegerType { Minimum = 0, Maximum = 10 }, false, "5")
    ], new ObjectType([new("written", new NumberType { Minimum = 0.5m }, true), new("tags", new ArrayType(Text), false)])
    {
        AdditionalProperties = new BooleanType()
    });

    private static readonly MethodSignature Delete = new("Dara.Samples.Files", "Delete", [new("path", Text, true, null)], null);

    private static readonly MethodDocumentation SaveDocumentation = new("Files.Save", "Saves a file",
        [new("path", "Where", IsConfigurable: true, IsHidden: false), new("size", "", IsConfigurable: true, IsHidden: true)]);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static PluginsContext Context(SqlDatabase database) => new(database.Options);

    private static AssemblyContents Contents(char hash, params MethodSignature[] methods)
    {
        return new AssemblyContents(new string(hash, 64), methods);
    }

    private static async Task<(FileStorageServer Server, Plugin Plugin)> SavePluginAsync(SqlDatabase database)
    {
        var server = FileStorageServer.CreateDefault(
            new FileStorageServerId(Guid.NewGuid()), new UserId(Guid.NewGuid()), "Test storage", "memory", "http://memory.test/dara-plugins", null);
        var plugin = Plugin.Create(server, new UserId(Guid.NewGuid()), [], "Files", null, Contents('a', Save, Delete), Now, [SaveDocumentation]);

        await using var context = Context(database);
        await new FileStorageServerRepository(context).AddAsync(server);
        await new PluginRepository(context).AddAsync(plugin);
        await context.SaveChangesAsync(Token);

        return (server, plugin);
    }

    [Fact]
    public async Task PluginKeepsReleasesSignaturesAndDocumentation()
    {
        await using var database = await sqlServer.CreateDatabaseAsync(ModuleSchema.Plugins);
        var (server, saved) = await SavePluginAsync(database);

        await using var context = Context(database);
        var plugin = await new PluginRepository(context).GetByIdAsync(saved.Id);

        Assert.Equal((server.Id, saved.OwnerId), (plugin.ServerId, plugin.OwnerId));
        Assert.Equal(saved.CurrentReleaseId, plugin.CurrentRelease.Id);
        var save = plugin.CurrentRelease.FindMethod("Files.Save")!;
        Assert.Equal(Save.Parameters.Select(p => (p.Name, p.IsRequired, p.DefaultJson)), save.Parameters.Select(p => (p.Name, p.IsRequired, p.DefaultJson)));
        Assert.Equal(Save.Parameters[0].Type, save.Parameters[0].Type);
        Assert.Equal(Save.Parameters[2].Type, save.Parameters[2].Type);
        var returns = Assert.IsType<ObjectType>(save.ReturnType);
        Assert.Equal(new NumberType { Minimum = 0.5m }, returns.Find("written")!.Type);
        Assert.IsType<BooleanType>(returns.AdditionalProperties);
        Assert.IsType<ArrayType>(returns.Find("tags")!.Type);
        Assert.Equal(["Append", "Replace"], Assert.IsType<StringType>(save.FindParameter("mode")!.Type).Enum!);
        Assert.Null(plugin.CurrentRelease.FindMethod("Files.Delete")!.ReturnType);

        var documentation = Assert.Single(plugin.GetDocumentationFor(plugin.CurrentReleaseId).Methods);
        Assert.Equal("Saves a file", documentation.Description);
        Assert.Equal(SaveDocumentation.Parameters, documentation.Parameters);
    }

    [Fact]
    public async Task ChangesOfPluginAreSaved()
    {
        await using var database = await sqlServer.CreateDatabaseAsync(ModuleSchema.Plugins);
        var (_, saved) = await SavePluginAsync(database);

        await using (var context = Context(database))
        {
            var plugin = await new PluginRepository(context).GetByIdAsync(saved.Id);
            plugin.ChangeDocumentation([SaveDocumentation with { Description = "Writes a file" }], Now.AddMinutes(1));
            plugin.UploadRelease(await new FileStorageServerRepository(context).GetByIdAsync(plugin.ServerId), Contents('b', Save), Now.AddMinutes(2));
            plugin.ChangeDetails([], "My files", "Files of the house");
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context(database))
        {
            var plugins = new PluginRepository(context);
            var plugin = Assert.Single(await plugins.GetByOwnerOnServerAsync(saved.ServerId, saved.OwnerId));

            Assert.Equal(("My files", "Files of the house"), (plugin.Name, plugin.Description));
            Assert.Equal(2, plugin.Releases.Count);
            Assert.Equal(new string('b', 64), plugin.CurrentRelease.Hash);
            Assert.Equal(3, plugin.Documentations.Count);
            Assert.Equal("Writes a file", plugin.GetDocumentationFor(plugin.CurrentReleaseId).FindMethod("Files.Save")!.Description);
            Assert.Equal(1, await plugins.CountLiveOnServerAsync(saved.ServerId));
        }
    }

    [Fact]
    public async Task InstallationIsRemovedAndItsSubscriberRemembersTheRevocation()
    {
        await using var database = await sqlServer.CreateDatabaseAsync(ModuleSchema.Plugins);
        var (_, plugin) = await SavePluginAsync(database);
        var clientId = new ClientId(Guid.NewGuid());
        var userId = new UserId(Guid.NewGuid());

        await using (var context = Context(database))
        {
            var subscriber = PluginSubscriber.Register(clientId, userId, hostsPlugins: true);
            await new PluginSubscriberRepository(context).AddAsync(subscriber);
            await new PluginInstallationRepository(context).AddAsync(PluginInstallation.Create(subscriber, plugin));
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context(database))
        {
            var subscribers = new PluginSubscriberRepository(context);
            var installations = new PluginInstallationRepository(context);
            var subscriber = await subscribers.FindByIdAsync(clientId);
            Assert.Equal(userId, subscriber!.UserId);
            Assert.True(await installations.ExistsAsync(clientId, plugin.Id));
            Assert.Single(await installations.GetByPluginAsync(plugin.Id));
            var installation = Assert.Single(await installations.GetBySubscriberAsync(clientId));
            Assert.Equal(InstallationStatus.Pending, installation.Status);

            installations.Remove(installation);
            subscriber.Revoke();
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context(database))
        {
            Assert.True((await new PluginSubscriberRepository(context).FindByIdAsync(clientId))!.IsRevoked);
            Assert.False(await new PluginInstallationRepository(context).ExistsAsync(clientId, plugin.Id));
        }
    }

    [Fact]
    public async Task InstallationKeepsItsReleasesAndSettings()
    {
        await using var database = await sqlServer.CreateDatabaseAsync(ModuleSchema.Plugins);
        var (_, plugin) = await SavePluginAsync(database);
        var installation = PluginInstallation.Create(PluginSubscriber.Register(new ClientId(Guid.NewGuid()), new UserId(Guid.NewGuid()), hostsPlugins: true), plugin);
        InstallationSetting[] settings =
        [
            new DisableMethod("Files.Delete"),
            new DefaultParameterValue("Files.Save", "path", "\"home\""),
            new FixedParameterValue("Files.Save", "size", "4")
        ];

        await using (var context = Context(database))
        {
            await new PluginInstallationRepository(context).AddAsync(installation);
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context(database))
        {
            var loaded = await new PluginInstallationRepository(context).GetByIdAsync(installation.Id);
            loaded.ConfirmInstalled(plugin, loaded.TargetReleaseId, new string('a', 64));
            loaded.ChangeSettings(plugin, settings);
            await context.SaveChangesAsync(Token);
        }

        await using (var context = Context(database))
        {
            var loaded = await new PluginInstallationRepository(context).GetByIdAsync(installation.Id);

            Assert.Equal(InstallationStatus.Installed, loaded.Status);
            Assert.Equal(plugin.CurrentReleaseId, loaded.InstalledReleaseId);
            Assert.Equal(settings, loaded.Settings);
        }
    }

    [Fact]
    public async Task FileStorageServerAndPlacesOfFilesAreSaved()
    {
        await using var database = await sqlServer.CreateDatabaseAsync(ModuleSchema.Plugins);
        var (savedServer, saved) = await SavePluginAsync(database);

        await using var context = Context(database);
        var server = await new FileStorageServerRepository(context).GetDefaultAsync();
        Assert.Equal((savedServer.Id, savedServer.OwnerId), (server.Id, server.OwnerId));
        Assert.Equal(("Test storage", "memory", "http://memory.test/dara-plugins", false), (server.Name, server.ServerTypeName, server.Url, server.HasAuthConfig));

        var release = (await new PluginRepository(context).GetByIdAsync(saved.Id)).CurrentRelease;
        Assert.Equal($"users/{saved.OwnerId.Value}/{saved.Id.Value}/{release.Id.Value}.dll", release.FileKey);
    }
}
