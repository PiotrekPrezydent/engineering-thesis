using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries.Events;
using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries.Rules;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginCollections;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations.Events;
using Dara.Server.Modules.Plugins.Domain.Plugins.Rules;
using static Dara.Server.Modules.Plugins.UnitTests.PluginSamples;

namespace Dara.Server.Modules.Plugins.UnitTests.ClientPluginRegistries;

public class ClientPluginRegistryTests
{
    private readonly PluginCollection _home = Collection("Home");
    private readonly PluginCollection _work = Collection("Work");
    private readonly CollectionSubscriber _owner;
    private readonly ClientPluginRegistry _registry;

    public ClientPluginRegistryTests()
    {
        _owner = CollectionSubscriber.Create(User(), [_home.Id, _work.Id]);
        _registry = ClientPluginRegistry.Create(new ClientId(Guid.NewGuid()), _owner.Id);
    }

    [Fact]
    public void AddedPluginGetsPendingInstallationOfCurrentRelease()
    {
        var plugin = _home.AddSample();

        var installation = _registry.AddPlugin(plugin, _owner);

        Assert.Equal(new RegisteredPlugin(plugin.Id, _home.Id), Assert.Single(_registry.Plugins));
        Assert.IsType<PluginAddedToClientDomainEvent>(Assert.Single(_registry.DomainEvents));
        Assert.Equal(_registry.Id, installation.ClientId);
        Assert.Equal(plugin.Id, installation.PluginId);
        Assert.Equal(plugin.CurrentReleaseId, installation.TargetReleaseId);
        Assert.Equal(InstallationStatus.Pending, installation.Status);
        Assert.False(installation.IsEnabled);
        Assert.Empty(installation.Functions);
        Assert.Equal(1, installation.Version);
        Assert.IsType<PluginInstallationChangedDomainEvent>(Assert.Single(installation.DomainEvents));
    }

    [Fact]
    public void SubscriptionsMustBeThoseOfTheOwner()
    {
        var stranger = CollectionSubscriber.Create(User(), [_home.Id]);

        AssertBroken<SubscriberMustBeClientOwnerRule>(() => _registry.AddPlugin(_home.AddSample(), stranger));
    }

    [Fact]
    public void PluginMustComeFromSubscribedCollection()
    {
        var plugin = Collection("Other").AddSample();

        AssertBroken<PluginMustComeFromSubscribedCollectionRule>(() => _registry.AddPlugin(plugin, _owner));
    }

    [Fact]
    public void RemovedPluginCannotBeAdded()
    {
        var plugin = _home.AddSample();
        plugin.Remove();

        AssertBroken<PluginMustNotBeRemovedRule>(() => _registry.AddPlugin(plugin, _owner));
    }

    [Fact]
    public void PluginCannotBeAddedTwice()
    {
        var plugin = _home.AddSample();
        _registry.AddPlugin(plugin, _owner);

        AssertBroken<PluginCannotBeAddedTwiceRule>(() => _registry.AddPlugin(plugin, _owner));
    }

    [Fact]
    public void RemovedPluginTakesItsInstallationWithANewerVersion()
    {
        var plugin = _home.AddSample();
        var installation = _registry.AddPlugin(plugin, _owner);
        var other = _registry.AddPlugin(_home.AddSample("Lights", Contents('b')), _owner);
        installation.ClearDomainEvents();

        var removed = _registry.RemovePlugin(plugin.Id, [installation, other]);

        Assert.Equal([installation], removed);
        Assert.Single(_registry.Plugins);
        Assert.Equal(2, installation.Version);
        var changed = Assert.IsType<PluginInstallationChangedDomainEvent>(Assert.Single(installation.DomainEvents));
        Assert.Equal(2, changed.Version);
        Assert.Contains(_registry.DomainEvents, e => e is PluginRemovedFromClientDomainEvent r && r.PluginId == plugin.Id);
    }

    [Fact]
    public void OnlyPluginOnClientCanBeRemoved()
    {
        AssertBroken<PluginMustBeOnClientRule>(() => _registry.RemovePlugin(_home.AddSample().Id, []));
    }

    [Fact]
    public void RemovedCollectionTakesOnlyItsPlugins()
    {
        var files = _registry.AddPlugin(_home.AddSample("Files"), _owner);
        var lights = _registry.AddPlugin(_home.AddSample("Lights", Contents('b')), _owner);
        var music = _registry.AddPlugin(_work.AddSample("Music", Contents('c')), _owner);

        var removed = _registry.RemoveCollection(_home.Id, [files, lights, music]);

        Assert.Equal([files, lights], removed);
        Assert.Equal(music.PluginId, Assert.Single(_registry.Plugins).PluginId);
    }

    [Fact]
    public void RemoveAllTakesEveryInstallationOfThisClient()
    {
        var files = _registry.AddPlugin(_home.AddSample("Files"), _owner);
        var music = _registry.AddPlugin(_work.AddSample("Music", Contents('c')), _owner);
        var otherClient = ClientPluginRegistry.Create(new ClientId(Guid.NewGuid()), _owner.Id).AddPlugin(_home.AddSample("Lights", Contents('b')), _owner);

        var removed = _registry.RemoveAll([files, music, otherClient]);

        Assert.Equal([files, music], removed);
        Assert.Empty(_registry.Plugins);
        Assert.Equal(1, otherClient.Version);
    }
}
