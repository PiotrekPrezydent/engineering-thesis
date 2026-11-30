using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.PluginCollections.Events;
using Dara.Server.Modules.Plugins.Domain.PluginCollections.Rules;
using Dara.Server.Modules.Plugins.Domain.Plugins.Rules;
using static Dara.Server.Modules.Plugins.UnitTests.PluginSamples;

namespace Dara.Server.Modules.Plugins.UnitTests.PluginCollections;

public class PluginCollectionTests
{
    [Fact]
    public void CreatedCollectionIsSubscribedByItsCreator()
    {
        var creator = User();

        var collection = PluginCollection.Create(creator, " Home ", "Devices at home", isDefault: true);

        Assert.Equal("Home", collection.Name);
        Assert.True(collection.IsDefault);
        var created = Assert.IsType<CollectionCreatedDomainEvent>(Assert.Single(collection.DomainEvents));
        Assert.Equal(collection.Id, created.CollectionId);
        Assert.Equal(creator, created.CreatorId);
    }

    [Fact]
    public void CollectionNameMustBeProvided()
    {
        AssertBroken<CollectionNameMustBeProvidedRule>(() => PluginCollection.Create(User(), " ", null));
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
