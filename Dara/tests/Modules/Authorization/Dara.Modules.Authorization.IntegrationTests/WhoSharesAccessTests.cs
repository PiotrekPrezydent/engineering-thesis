using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using static Dara.Modules.Authorization.IntegrationTests.AccessWorld;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Authorization.IntegrationTests;

// who may give an account the access to a plugin or a storage server and take it back, and what a refused caller learns.
// Every call here is refused, so the tests share one world
public class WhoSharesAccessTests(AccessWorld world) : IClassFixture<AccessWorld>
{
    // they see the plugin, so the refusal says why: a device of its owner, its reader and the owner of its server. It says
    // the same about an account without the access, so they do not learn who has it
    [Theory]
    [InlineData(CleosPhone)]
    [InlineData(DansPanel)]
    [InlineData(AnnasPanel)]
    public async Task CallerThatSeesThePluginButDoesNotManageItIsRefused(string caller)
    {
        await AssertBrokenAsync<GranterMustManageAccessRule>(() => world.GrantAsync(caller, CleosPlugin, "reader", User, Emil));
        await AssertBrokenAsync<GranterMustManageAccessRule>(() => world.RevokeAsync(caller, CleosPlugin, "reader", User, Dan));
        await AssertBrokenAsync<GranterMustManageAccessRule>(() => world.RevokeAsync(caller, CleosPlugin, "reader", User, Emil));
        await AssertBrokenAsync<GranterMustManageAccessRule>(() => world.ReadRelationsAsync(caller, CleosPlugin));

        await AssertReadersAreTheSameAsync();
    }

    // for a stranger the plugin does not exist: the answer is the one for an id that nobody has, whether the relation it
    // asks about exists or not
    [Theory]
    [InlineData(EmilsPanel)]
    [InlineData(AnnasLostPhone)]
    public async Task StrangerCannotTellAHiddenPluginFromAMissingOne(string caller)
    {
        var hidden = world[CleosPlugin];
        var missing = Guid.NewGuid();

        foreach (var id in new[] { hidden, missing })
        {
            await AssertNotFoundAsync(id, () => world.GrantAsync(caller, Plugin, id, "reader", User, Emil));
            await AssertNotFoundAsync(id, () => world.RevokeAsync(caller, Plugin, id, "reader", User, Dan));
            await AssertNotFoundAsync(id, () => world.RevokeAsync(caller, Plugin, id, "reader", User, Emil));
            await AssertNotFoundAsync(id, () => world.ReadRelationsAsync(caller, Plugin, id));
        }

        await AssertReadersAreTheSameAsync();
    }

    // these relations come only from what happens in the modules; even the one who manages the object does not change them
    [Theory]
    [InlineData(AnnasPhone, AnnasGroup, "member", "member", EmilsPhone, BensPhone)]
    [InlineData(CleosPanel, CleosPlugin, "owner", "user", Emil, Cleo)]
    [InlineData(AnnasPanel, AnnasServer, "owner", "user", Emil, Anna)]
    [InlineData(AnnasPanel, Anna, "authorized_client", "client", EmilsPhone, AnnasPhone)]
    public async Task OnlyReadersAreSharedByHand(string manager, string obj, string relation, string subjectType, string newSubject, string presentSubject)
    {
        ResourceType type = new(subjectType);

        await AssertBrokenAsync<RelationMustBeGrantableRule>(() => world.GrantAsync(manager, obj, relation, type, newSubject));
        await AssertBrokenAsync<RelationMustBeGrantableRule>(() => world.RevokeAsync(manager, obj, relation, type, presentSubject));
    }

    // a reader is an account: neither one device nor a part of an account
    [Fact]
    public async Task ReaderIsAlwaysAWholeAccount()
    {
        var devicesOfTheAccount = SubjectTypeRef.Userset(User, new RelationName("authorized_client"));

        await AssertBrokenAsync<RelationMustBeDeclaredRule>(() => world.GrantAsync(CleosPanel, CleosPlugin, "reader", Client, EmilsPhone));
        await AssertBrokenAsync<RelationMustBeDeclaredRule>(() => world.GrantAsync(CleosPanel, CleosPlugin, "reader", devicesOfTheAccount, Emil));
        await AssertBrokenAsync<RelationMustBeDeclaredRule>(() => world.RevokeAsync(CleosPanel, CleosPlugin, "reader", Client, DansPhone));

        await AssertReadersAreTheSameAsync();
    }

    private async Task AssertReadersAreTheSameAsync()
    {
        Assert.Equal(["owner Cleo", "parent Anna's server", "reader Dan"], await world.ReadRelationsAsync(CleosPanel, CleosPlugin));
    }

    private static async Task AssertNotFoundAsync(Guid id, Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<EntityNotFoundException>(action);
        Assert.Equal(("plugin", (object)id), (exception.Entity, exception.Id));
    }
}
