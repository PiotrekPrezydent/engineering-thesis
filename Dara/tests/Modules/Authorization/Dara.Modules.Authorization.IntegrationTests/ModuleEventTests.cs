using Dara.BuildingBlocks.Application.AccessControl;
using static Dara.Modules.Authorization.IntegrationTests.AccessWorld;

namespace Dara.Modules.Authorization.IntegrationTests;

// the other modules change the rights only with events, and an event can come twice or after a later one
public class ModuleEventTests
{
    [Fact]
    public async Task ClientHasTheRightsOfAMemberFromJoiningToLeaving()
    {
        await using var world = await CreateAsync();
        var joined = world.Add(AnnasGroup, "member", Member, EmilsPhone);
        Assert.False(await world.MayAsync(EmilsPhone, "send_group_message", AnnasGroup));

        await world.ChangeAsync(joined);
        Assert.True(await world.MayAsync(EmilsPhone, "send_group_message", AnnasGroup));

        await world.ChangeAsync(world.Remove(AnnasGroup, "member", Member, EmilsPhone));
        Assert.Equal([AnnasPhone, BensPhone, CleosPhone, DansPhone], await world.WhoMayAsync("send_group_message", AnnasGroup));
    }

    [Fact]
    public async Task RelationAddedAgainIsStillRemovedOnce()
    {
        await using var world = await CreateAsync();
        var joined = EventOf(world.Add(AnnasGroup, "member", Member, EmilsPhone));

        // the same event twice, then a new one with the same change
        Assert.Equal(0, await world.Host.PublishAsync(joined));
        Assert.Equal(0, await world.Host.PublishAsync(joined));
        await world.ChangeAsync(world.Add(AnnasGroup, "member", Member, EmilsPhone));
        Assert.True(await world.MayAsync(EmilsPhone, "get_group", AnnasGroup));

        await world.ChangeAsync(world.Remove(AnnasGroup, "member", Member, EmilsPhone));
        Assert.False(await world.MayAsync(EmilsPhone, "get_group", AnnasGroup));
    }

    // a late copy of an old event must not bring the rights back
    [Fact]
    public async Task OldEventThatComesAgainAfterTheMemberLeftChangesNothing()
    {
        await using var world = await CreateAsync();
        var joined = EventOf(world.Add(AnnasGroup, "member", Member, EmilsPhone));
        await world.Host.PublishAsync(joined);
        await world.ChangeAsync(world.Remove(AnnasGroup, "member", Member, EmilsPhone));

        await world.Host.PublishAsync(joined);

        Assert.False(await world.MayAsync(EmilsPhone, "get_group", AnnasGroup));
    }

    // the event of the joining waited for a retry, and the member left in the meantime
    [Fact]
    public async Task MemberThatLeftGetsNoRightsFromALateEventOfItsJoining()
    {
        await using var world = await CreateAsync();
        var joined = EventOf(world.Add(BensGroup, "member", Member, EmilsPhone));
        var left = EventOf(world.Remove(BensGroup, "member", Member, EmilsPhone));

        await world.Host.PublishAsync(left);
        Assert.Equal(0, await world.Host.PublishAsync(joined));

        Assert.False(await world.MayAsync(EmilsPhone, "get_group", BensGroup));
    }

    [Fact]
    public async Task MemberThatCameBackKeepsItsRightsAfterALateEventOfItsLeaving()
    {
        await using var world = await CreateAsync();
        var left = EventOf(world.Remove(AnnasGroup, "member", Member, DansPhone));
        var joinedAgain = EventOf(world.Add(AnnasGroup, "member", Member, DansPhone));

        await world.Host.PublishAsync(joinedAgain);
        Assert.Equal(0, await world.Host.PublishAsync(left));

        Assert.True(await world.MayAsync(DansPhone, "send_group_message", AnnasGroup));
    }

    [Fact]
    public async Task MemberThatLeftAndCameBackHasItsRightsAgain()
    {
        await using var world = await CreateAsync();

        await world.ChangeAsync(world.Remove(AnnasGroup, "member", Member, DansPhone));
        await world.ChangeAsync(world.Add(AnnasGroup, "member", Member, DansPhone));

        Assert.True(await world.MayAsync(DansPhone, "send_group_message", AnnasGroup));
    }

    // a stolen phone revoked right after its registration
    [Fact]
    public async Task RevokedClientGetsNoRightsFromALateEventOfItsRegistration()
    {
        await using var world = await CreateAsync();
        var registered = EventOf(world.Add(Anna, "authorized_client", Client, EmilsPhone), world.Add(EmilsPhone, "controlled_by", User, Anna));
        var revoked = EventOf(RelationChanges.RemoveObject(Client, world[EmilsPhone]));

        await world.Host.PublishAsync(revoked);
        Assert.Equal(0, await world.Host.PublishAsync(registered));

        Assert.False(await world.MayAsync(EmilsPhone, "get_user", Anna));
        Assert.False(await world.MayAsync(AnnasPanel, "act_as_client", EmilsPhone));
    }

    [Fact]
    public async Task RelationRemovedAgainChangesNothing()
    {
        await using var world = await CreateAsync();

        await world.ChangeAsync(world.Remove(AnnasGroup, "member", Member, DansPhone));
        await world.ChangeAsync(world.Remove(AnnasGroup, "member", Member, DansPhone));

        Assert.Equal([AnnasPhone, BensPhone, CleosPhone], await world.WhoMayAsync("get_group", AnnasGroup));
    }

    [Fact]
    public async Task NobodyHasRightsToADeletedGroup()
    {
        await using var world = await CreateAsync();

        await world.ChangeAsync(RelationChanges.RemoveObject(Group, world[AnnasGroup]));

        Assert.Empty(await world.WhoMayAsync("get_group", AnnasGroup));
        Assert.Empty(await world.WhoMayAsync("delete_group", AnnasGroup));
        Assert.Equal([BensPhone], await world.WhoMayAsync("get_group", BensGroup));
    }

    // the plugin stays, but nobody reads it any more only because it was on that server
    [Fact]
    public async Task RemovedServerGivesNoRightsToItsPlugins()
    {
        await using var world = await CreateAsync();

        await world.ChangeAsync(RelationChanges.RemoveObject(Server, world[AnnasServer]));

        Assert.Empty(await world.WhoMayAsync("get_storage_server", AnnasServer));
        Assert.Equal([CleosPanel, CleosPhone, DansPanel, DansPhone], await world.WhoMayAsync("get_plugin", CleosPlugin));
        Assert.Equal([CleosPanel], await world.WhoMayAsync("remove_plugin", CleosPlugin));
        Assert.Equal(["owner Cleo", "reader Dan"], await world.ReadRelationsAsync(CleosPanel, CleosPlugin));
    }

    // a stolen phone loses everything it had through its account, and the panel does not act for it any more
    [Fact]
    public async Task RevokedClientLosesTheRightsOfItsAccount()
    {
        await using var world = await CreateAsync();
        Assert.True(await world.MayAsync(BensPhone, "get_storage_server", AnnasServer));

        await world.ChangeAsync(RelationChanges.RemoveObject(Client, world[BensPhone]));

        Assert.Equal([BensPanel], await world.WhoMayAsync("get_user", Ben));
        Assert.False(await world.MayAsync(BensPhone, "get_storage_server", AnnasServer));
        Assert.Empty(await world.ListAsync(BensPhone, Plugin, "get_plugin"));
        Assert.False(await world.MayAsync(BensPanel, "act_as_client", BensPhone));
        Assert.True(await world.MayAsync(BensPanel, "get_storage_server", AnnasServer));
    }

    // an event is applied whole or not at all, and a bad one does not stop the next
    [Fact]
    public async Task EventWithAnUnknownRelationChangesNothingAndTheNextOneWorks()
    {
        await using var world = await CreateAsync();

        var givenUp = await world.Host.PublishAsync(EventOf(
            world.Add(AnnasGroup, "member", Member, EmilsPhone),
            world.Add(AnnasGroup, "admin", Member, EmilsPhone)));

        Assert.Equal(1, givenUp);
        Assert.False(await world.MayAsync(EmilsPhone, "get_group", AnnasGroup));

        await world.Host.PublishAsync(EventOf(world.Add(AnnasGroup, "member", Member, EmilsPhone)));
        Assert.True(await world.MayAsync(EmilsPhone, "get_group", AnnasGroup));
    }
}
