using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.GetSubjectRelations;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using Dara.Modules.Authorization.Integration.RelationTuples;
using static Dara.Modules.Authorization.IntegrationTests.AccessWorld;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Authorization.IntegrationTests;

// an account gets the access to a plugin or a storage server from its owner and loses it again
public class SharedAccessTests
{
    [Fact]
    public async Task GrantedAccountSeesAndInstallsThePluginWithEveryClient()
    {
        await using var world = await CreateAsync();
        Assert.False(await world.MayAsync(EmilsPhone, "install_plugin", CleosPlugin));

        await world.GrantAsync(CleosPanel, CleosPlugin, "reader", User, Emil);

        foreach (var client in new[] { EmilsPanel, EmilsPhone })
        {
            Assert.True(await world.MayAsync(client, "get_plugin", CleosPlugin));
            Assert.Equal([CleosPlugin, EmilsPlugin], await world.ListAsync(client, Plugin, "install_plugin"));
            Assert.False(await world.MayAsync(client, "change_plugin", CleosPlugin));
        }
    }

    [Fact]
    public async Task ReaderOfAServerAlsoGetsThePluginsOnIt()
    {
        await using var world = await CreateAsync();
        Assert.Equal([EmilsPlugin], await world.ListAsync(EmilsPhone, Plugin, "install_plugin"));

        await world.GrantAsync(AnnasPanel, AnnasServer, "reader", User, Emil);

        Assert.Equal([AnnasServer, EmilsServer], await world.ListAsync(EmilsPhone, Server, "get_storage_server"));
        Assert.Equal([CleosPlugin, EmilsPlugin], await world.ListAsync(EmilsPhone, Plugin, "install_plugin"));
    }

    [Fact]
    public async Task AccessTakenBackEndsForThatAccountOnly()
    {
        await using var world = await CreateAsync();
        await world.GrantAsync(CleosPanel, CleosPlugin, "reader", User, Emil);

        await world.RevokeAsync(CleosPanel, CleosPlugin, "reader", User, Dan);

        Assert.False(await world.MayAsync(DansPanel, "get_plugin", CleosPlugin));
        Assert.False(await world.MayAsync(DansPhone, "install_plugin", CleosPlugin));
        Assert.Empty(await world.ListAsync(DansPhone, Plugin, "get_plugin"));
        Assert.Equal(["owner Cleo", "parent Anna's server", "reader Emil"], await world.ReadRelationsAsync(CleosPanel, CleosPlugin));
    }

    // otherwise one relation would stay after the access is taken back
    [Fact]
    public async Task AccessGrantedTwiceIsTakenBackOnce()
    {
        await using var world = await CreateAsync();

        await world.GrantAsync(CleosPanel, CleosPlugin, "reader", User, Dan);
        Assert.Equal(["owner Cleo", "parent Anna's server", "reader Dan"], await world.ReadRelationsAsync(CleosPanel, CleosPlugin));

        await world.RevokeAsync(CleosPanel, CleosPlugin, "reader", User, Dan);
        Assert.False(await world.MayAsync(DansPhone, "get_plugin", CleosPlugin));
    }

    [Fact]
    public async Task AccessTakenBackLeavesTheRelationsOfThatAccount()
    {
        await using var world = await CreateAsync();
        Assert.Contains(CleosPlugin, await ReadOwnAsync());

        await world.RevokeAsync(CleosPanel, CleosPlugin, "reader", User, Dan);

        Assert.DoesNotContain(CleosPlugin, await ReadOwnAsync());

        async Task<IEnumerable<string>> ReadOwnAsync() =>
            (await world.Host.QueryAsync<GetSubjectRelationsQuery, List<RelationTupleDto>>(
                    new GetSubjectRelationsQuery([new("client", world[DansPhone]), new("user", world[Dan])])))
                .Select(r => world.NameOf(r.ObjectId));
    }

    [Fact]
    public async Task AccessTakenBackCanBeGrantedAgain()
    {
        await using var world = await CreateAsync();
        await world.RevokeAsync(CleosPanel, CleosPlugin, "reader", User, Dan);

        await world.GrantAsync(CleosPanel, CleosPlugin, "reader", User, Dan);

        Assert.True(await world.MayAsync(DansPhone, "install_plugin", CleosPlugin));
        Assert.Equal(["owner Cleo", "parent Anna's server", "reader Dan"], await world.ReadRelationsAsync(CleosPanel, CleosPlugin));
    }

    [Fact]
    public async Task AccessTakenBackCannotBeTakenBackAgain()
    {
        await using var world = await CreateAsync();
        await world.RevokeAsync(CleosPanel, CleosPlugin, "reader", User, Dan);

        await AssertBrokenAsync<RelationMustBeEstablishedRule>(() => world.RevokeAsync(CleosPanel, CleosPlugin, "reader", User, Dan));
    }

    [Fact]
    public async Task AccessThatWasNotGrantedCannotBeTakenBack()
    {
        await using var world = await CreateAsync();

        await AssertBrokenAsync<RelationMustBeEstablishedRule>(() => world.RevokeAsync(CleosPanel, CleosPlugin, "reader", User, Emil));

        Assert.Equal(["owner Cleo", "parent Anna's server", "reader Dan"], await world.ReadRelationsAsync(CleosPanel, CleosPlugin));
    }

    // the host tells the account about it, so its clients read their lists again
    [Fact]
    public async Task HostLearnsAboutEveryRealChangeAndOnlyAboutIt()
    {
        await using var world = await CreateAsync();

        await world.GrantAsync(CleosPanel, CleosPlugin, "reader", User, Emil);
        await world.GrantAsync(CleosPanel, CleosPlugin, "reader", User, Emil);
        await world.Host.WaitForEmptyQueuesAsync();
        var change = ("plugin", world[CleosPlugin], "user", world[Emil]);
        Assert.Equal([change], Learned());

        await world.RevokeAsync(CleosPanel, CleosPlugin, "reader", User, Emil);
        await world.Host.WaitForEmptyQueuesAsync();
        Assert.Equal([change, change], Learned());

        IEnumerable<(string, Guid, string, Guid)> Learned() => world.Host.Published.Of<RelationsChangedIntegrationEvent>()
            .Select(e => (e.ObjectType, e.ObjectId, e.SubjectType, e.SubjectId));
    }
}
