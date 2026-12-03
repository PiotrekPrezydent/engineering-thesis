using Dara.Modules.Plugins.Domain.PluginCollections;
using Dara.Modules.Plugins.Domain.PluginCollections.Events;
using Dara.Modules.Plugins.Domain.PluginCollections.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using static Dara.Modules.Plugins.UnitTests.PluginSamples;

namespace Dara.Modules.Plugins.UnitTests.PluginCollections;

public class PluginCollectionTests
{
    [Fact]
    public void CreatedCollectionIsSubscribedByItsCreator()
    {
        var creator = User();

        var collection = PluginCollection.Create(creator, " Home ", "Devices at home", Server(), isDefault: true);

        Assert.Equal("Home", collection.Name);
        Assert.True(collection.IsDefault);
        var created = Assert.IsType<CollectionCreatedDomainEvent>(Assert.Single(collection.DomainEvents));
        Assert.Equal(collection.Id, created.CollectionId);
        Assert.Equal(creator, created.CreatorId);
    }

    [Fact]
    public void DefaultCollectionStoresInTheServerFolder()
    {
        var server = Server();

        var collection = Collection(isDefault: true, server: server);

        Assert.Equal(server.Id, collection.FileStorageServerId);
        Assert.Equal($"server/{collection.Id.Value}", collection.ContainerPath);
    }

    [Fact]
    public void PersonalCollectionStoresInTheFolderOfItsCreator()
    {
        var creator = User();
        var server = Server();

        var collection = PluginCollection.Create(creator, "Home", null, server);

        Assert.Equal(server.Id, collection.FileStorageServerId);
        Assert.Equal($"users/{creator.Value}/{collection.Id.Value}", collection.ContainerPath);
    }

    [Fact]
    public void AddedPluginStoresItsFirstReleaseWhereTheCollectionSays()
    {
        var collection = Collection();

        var plugin = collection.AddSample(contents: Contents('A'));

        var release = plugin.CurrentRelease;
        Assert.Equal(collection.FileStorageServerId, release.FileStorageServerId);
        Assert.Equal(collection.ContainerPath, release.ContainerPath);
        Assert.Equal($"{plugin.Id.Value}/{new string('a', 64)}.dll", release.RemoteFileName);
        Assert.Equal($"{collection.ContainerPath}/{plugin.Id.Value}/{new string('a', 64)}.dll", release.ObjectKey);
        Assert.Null(release.LastValidatedAt);
    }

    [Fact]
    public void CollectionNameMustBeProvided()
    {
        AssertBroken<CollectionNameMustBeProvidedRule>(() => PluginCollection.Create(User(), " ", null, Server()));
    }

    [Fact]
    public void AddedPluginBelongsToTheCollection()
    {
        var collection = Collection();

        var plugin = collection.AddSample(" Files ");

        Assert.Equal(collection.Id, plugin.CollectionId);
        Assert.Equal("Files", plugin.Name);
    }

    [Fact]
    public void PluginNameMustBeProvided()
    {
        AssertBroken<PluginNameMustBeProvidedRule>(() => Collection().AddSample(" "));
    }

    [Fact]
    public void PluginNameMustBeUniqueInCollectionIgnoringCase()
    {
        var collection = Collection();
        var files = collection.AddSample("Files");

        AssertBroken<PluginNameMustBeUniqueInCollectionRule>(() => collection.AddSample("files", collectionPlugins: [files]));
    }

    [Fact]
    public void RemovedPluginFreesItsName()
    {
        var collection = Collection();
        var files = collection.AddSample("Files");
        files.Remove();

        var again = collection.AddSample("Files", collectionPlugins: [files]);

        Assert.NotEqual(files.Id, again.Id);
    }

    [Fact]
    public void PluginsOfOtherCollectionsDoNotTakeTheName()
    {
        var other = Collection("Work").AddSample("Files");

        var plugin = Collection().AddSample("Files", collectionPlugins: [other]);

        Assert.Equal("Files", plugin.Name);
    }
}
