using Dara.Server.Modules.Identity.Integration;
using Dara.Server.Modules.Plugins.Application.Collections.GetCollections;

namespace Dara.Server.Modules.Plugins.IntegrationTests.Application;

// collections and who is subscribed to them
public class CollectionsTests
{
    private static Task<IReadOnlyList<CollectionDto>> GetCollectionsAsync(PluginsModuleHost host, Guid userId)
    {
        return host.QueryAsync<GetCollectionsQuery, IReadOnlyList<CollectionDto>>(new GetCollectionsQuery(userId));
    }

    [Fact]
    public async Task NewAccountSubscribesTheDefaultCollections()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var defaultId = await Scenario.CreateCollectionAsync(host, Guid.NewGuid(), "Server", isDefault: true);
        var otherId = await Scenario.CreateCollectionAsync(host, Guid.NewGuid(), "Other");
        var userId = Guid.NewGuid();

        await host.EventBus.PublishAsync(new NewUserCreatedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, userId, Guid.NewGuid()));

        await PluginsModuleHost.WaitUntilAsync(
            async () => (await GetCollectionsAsync(host, userId)).Any(c => c.Id == defaultId && c.IsSubscribed),
            "the new account subscribes the default collection");
        var collections = await GetCollectionsAsync(host, userId);
        Assert.False(collections.Single(c => c.Id == otherId).IsSubscribed);
        Assert.Equal(["Other", "Server"], collections.Select(c => c.Name));
    }

    [Fact]
    public async Task CreatorIsSubscribedRightAfterTheCommandEvenBeforeItsAccountEvent()
    {
        await using var host = await PluginsModuleHost.StartAsync(Scenario.Token);
        var creatorId = Guid.NewGuid();

        var collectionId = await Scenario.CreateCollectionAsync(host, creatorId, "Mine");

        var collection = Assert.Single(await GetCollectionsAsync(host, creatorId));
        Assert.Equal(collectionId, collection.Id);
        Assert.True(collection.IsSubscribed);

        // the account event comes later and changes nothing
        await host.EventBus.PublishAsync(new NewUserCreatedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, creatorId, Guid.NewGuid()));
        await Task.Delay(300, Scenario.Token);
        Assert.True(Assert.Single(await GetCollectionsAsync(host, creatorId)).IsSubscribed);
    }
}
