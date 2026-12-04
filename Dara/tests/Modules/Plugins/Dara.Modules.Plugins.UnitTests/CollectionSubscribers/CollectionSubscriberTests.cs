using Dara.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Modules.Plugins.Domain.CollectionSubscribers.Events;
using Dara.Modules.Plugins.Domain.CollectionSubscribers.Rules;
using static Dara.Modules.Plugins.UnitTests.PluginSamples;

namespace Dara.Modules.Plugins.UnitTests.CollectionSubscribers;

public class CollectionSubscriberTests
{
    [Fact]
    public void NewSubscriberHasEveryDefaultCollection()
    {
        var defaults = new[] { Collection("Server", true).Id, Collection("Tools", true).Id };

        var subscriber = CollectionSubscriber.Create(User(), defaults);

        Assert.Equal(defaults, subscriber.Subscriptions.Select(s => s.CollectionId));
        Assert.True(subscriber.IsSubscribed(defaults[1]));
        Assert.Equal(defaults, subscriber.DomainEvents.Cast<CollectionSubscribedDomainEvent>().Select(e => e.CollectionId));
    }

    [Fact]
    public void CollectionIsSubscribedOnce()
    {
        var subscriber = CollectionSubscriber.Create(User(), []);
        var home = Collection();

        subscriber.Subscribe(home);

        Assert.True(subscriber.IsSubscribed(home.Id));
        Assert.Equal(home.Id, Assert.IsType<CollectionSubscribedDomainEvent>(Assert.Single(subscriber.DomainEvents)).CollectionId);
        AssertBroken<CollectionCannotBeSubscribedTwiceRule>(() => subscriber.Subscribe(home));
    }

    [Fact]
    public void UnsubscribedCollectionRaisesEvent()
    {
        var home = Collection();
        var subscriber = CollectionSubscriber.Create(User(), [home.Id]);
        subscriber.ClearDomainEvents();

        subscriber.Unsubscribe(home.Id);

        Assert.False(subscriber.IsSubscribed(home.Id));
        var unsubscribed = Assert.IsType<CollectionUnsubscribedDomainEvent>(Assert.Single(subscriber.DomainEvents));
        Assert.Equal(subscriber.Id, unsubscribed.UserId);
        Assert.Equal(home.Id, unsubscribed.CollectionId);
    }

    [Fact]
    public void OnlySubscribedCollectionCanBeUnsubscribed()
    {
        var subscriber = CollectionSubscriber.Create(User(), []);

        AssertBroken<CollectionMustBeSubscribedRule>(() => subscriber.Unsubscribe(Collection().Id));
    }
}
