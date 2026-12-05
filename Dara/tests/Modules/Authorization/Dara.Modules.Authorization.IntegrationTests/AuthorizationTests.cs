using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access.CheckAccess;
using Dara.Modules.Authorization.Application.Access.GetSchema;
using Dara.Modules.Authorization.Application.Access.IsAuthorized;
using Dara.Modules.Authorization.Application.RelationTuples.GetMyRelations;
using Dara.Modules.Authorization.Application.RelationTuples.GrantRelation;
using Dara.Modules.Authorization.Application.RelationTuples.RevokeRelation;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using Dara.Modules.Authorization.Infrastructure.Access;
using Microsoft.Extensions.DependencyInjection;
using static Dara.Modules.Authorization.IntegrationTests.TestAccess;

namespace Dara.Modules.Authorization.IntegrationTests;

public class AuthorizationTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheStartBuildsTheSchemaOfTheModulesInMemory()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);

        var resources = await host.QueryAsync<GetAccessSchemaQuery, List<AccessResourceDto>>(new GetAccessSchemaQuery());

        var folder = Assert.Single(resources, r => r.Type == Folder);
        Assert.Equal("test", folder.Module);
        Assert.Equal([("owner", Client, false), ("viewer", Client, true)], folder.Relations.Select(r => (r.Name, r.SubjectType, r.Grantable)));
        Assert.Contains(folder.Permissions, p => p.Code == $"{Folder}:read" && p.Expression == "owner + viewer");
        var server = Assert.Single(resources, r => r.Type == "authorization.server");
        Assert.Equal(("admin", Client), (server.Relations.Single().Name, server.Relations.Single().SubjectType));
    }

    [Fact]
    public async Task ARelationEventGivesAccessAlongTheArrowsAndItsRemovalTakesItAway()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var client = Guid.NewGuid();
        var other = Guid.NewGuid();
        var folder = Guid.NewGuid();
        var item = Guid.NewGuid();

        await EstablishAsync(host, Folder, folder, "owner", Client, client);
        await EstablishAsync(host, Item, item, "folder", Folder, folder);

        Assert.True(await IsAuthorizedAsync(host, client, $"{Folder}:manage_access", folder));
        Assert.True(await IsAuthorizedAsync(host, client, $"{Item}:read", item));
        Assert.False(await IsAuthorizedAsync(host, other, $"{Item}:read", item));
        Assert.False(await IsAuthorizedAsync(host, client, $"{Item}:read", Guid.NewGuid()));

        // a repeated event changes nothing
        await EstablishAsync(host, Folder, folder, "owner", Client, client);
        Assert.Equal(1, await host.ReadAsync(r => r.Query<RelationTuple>().Count(t => t.Relation == "owner")));

        await host.EventBus.PublishAsync(new RelationRemovedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, Folder, EntityIds.Of(folder), "owner",
            Client, EntityIds.Of(client)));
        await host.WaitUntilAsync(r => !r.Query<RelationTuple>().Any(t => t.Relation == "owner"), "the owner tuple removed");
        Assert.False(await IsAuthorizedAsync(host, client, $"{Item}:read", item));
    }

    [Fact]
    public async Task ARemovedClientTakesItsTuplesAlong()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var owner = Guid.NewGuid();
        var viewer = Guid.NewGuid();
        var folder = Guid.NewGuid();
        await EstablishAsync(host, Folder, folder, "owner", Client, owner);
        await host.ExecuteAsync(Grant(owner, folder, "viewer", viewer));
        Assert.True(await IsAuthorizedAsync(host, viewer, $"{Folder}:read", folder));

        await host.EventBus.PublishAsync(new EntityRemovedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, Client, EntityIds.Of(owner)));
        await host.EventBus.PublishAsync(new EntityRemovedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, Client, EntityIds.Of(viewer)));
        await host.WaitUntilAsync(r => !r.Query<RelationTuple>().Any(), "the tuples of the removed clients are gone");

        Assert.False(await IsAuthorizedAsync(host, owner, $"{Folder}:edit", folder));
    }

    [Fact]
    public async Task ACallerWithManageAccessGrantsAndRevokesTheGrantableRelations()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var owner = Guid.NewGuid();
        var reader = Guid.NewGuid();
        var other = Guid.NewGuid();
        var folder = Guid.NewGuid();
        var item = Guid.NewGuid();
        await EstablishAsync(host, Folder, folder, "owner", Client, owner);
        await EstablishAsync(host, Item, item, "folder", Folder, folder);

        await host.ExecuteAsync(Grant(owner, folder, "viewer", reader));
        var check = await host.QueryAsync<CheckAccessQuery, AccessCheckDto>(new CheckAccessQuery(reader, $"{Item}:read", EntityIds.Of(item)));
        var mine = await host.QueryAsync<GetMyRelationsQuery, List<RelationTupleDto>>(new GetMyRelationsQuery(reader));

        Assert.True(check.Allowed);
        Assert.Equal($"{Item}:{item}#folder@{Folder}:{folder} > {Folder}:{folder}#viewer@{Client}:{reader}", check.Via);
        Assert.Equal((Folder, EntityIds.Of(folder), "viewer"), (Assert.Single(mine).ObjectType, mine[0].ObjectId, mine[0].Relation));
        Assert.False(await IsAuthorizedAsync(host, reader, $"{Folder}:edit", folder));

        await AssertBrokenAsync<GranterMustManageAccessRule>(host, Grant(reader, folder, "viewer", other));
        await AssertBrokenAsync<RelationMustBeGrantableRule>(host, Grant(owner, folder, "owner", other));
        await AssertBrokenAsync<RelationCannotBeEstablishedTwiceRule>(host, Grant(owner, folder, "viewer", reader));
        await AssertBrokenAsync<RelationMustBeDeclaredRule>(host, Grant(owner, folder, "editor", other));

        await AssertBrokenAsync<GranterMustManageAccessRule>(host, Revoke(reader, folder, "viewer", reader));
        await host.ExecuteAsync(Revoke(owner, folder, "viewer", reader));
        Assert.False(await IsAuthorizedAsync(host, reader, $"{Item}:read", item));
        await AssertBrokenAsync<RelationMustBeEstablishedRule>(host, Revoke(owner, folder, "viewer", reader));
    }

    [Fact]
    public async Task TheServerAdminGrantsAndRevokesOnEveryEntity()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var admin = Guid.NewGuid();
        var other = Guid.NewGuid();
        var folder = Guid.NewGuid();

        await host.EventBus.PublishAsync(new RelationEstablishedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, "authorization.server", "main", "admin",
            Client, EntityIds.Of(admin)));
        await host.WaitUntilAsync(r => r.Query<RelationTuple>().Any(t => t.Relation == "admin"), "the admin tuple stored");

        await host.ExecuteAsync(Grant(admin, folder, "viewer", other));
        Assert.True(await IsAuthorizedAsync(host, other, $"{Folder}:read", folder));
        Assert.False(await IsAuthorizedAsync(host, admin, $"{Folder}:read", folder));

        await host.ExecuteAsync(Revoke(admin, folder, "viewer", other));
        Assert.False(await IsAuthorizedAsync(host, other, $"{Folder}:read", folder));
    }

    [Fact]
    public async Task AHostWhoseModulesDeclareAnInvalidSchemaRefusesToStart()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var services = new ServiceCollection()
            .AddSingleton(host.Root.AccessSchema)
            .AddSingleton(Test())
            .BuildServiceProvider();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => new AccessSchemaStartup(host.Root, services).StartingAsync(Token));

        Assert.Contains("exactly one resource type is the caller type", error.Message);
    }

    private static GrantRelationCommand Grant(Guid sender, Guid folder, string relation, Guid subject) =>
        new(sender, Folder, EntityIds.Of(folder), relation, Client, EntityIds.Of(subject));

    private static RevokeRelationCommand Revoke(Guid sender, Guid folder, string relation, Guid subject) =>
        new(sender, Folder, EntityIds.Of(folder), relation, Client, EntityIds.Of(subject));

    private static async Task EstablishAsync(AuthorizationModuleHost host, string objectType, Guid objectId, string relation, string subjectType,
        Guid subjectId)
    {
        var objectKey = EntityIds.Of(objectId);
        var subjectKey = EntityIds.Of(subjectId);
        await host.EventBus.PublishAsync(new RelationEstablishedIntegrationEvent(Guid.NewGuid(), DateTime.UtcNow, objectType, objectKey, relation,
            subjectType, subjectKey));
        await host.WaitUntilAsync(r => r.Query<RelationTuple>().Any(t => t.ObjectId == objectKey && t.Relation == relation && t.SubjectId == subjectKey),
            $"{objectType}#{relation} stored");
    }

    private static Task<bool> IsAuthorizedAsync(AuthorizationModuleHost host, Guid senderId, string permissionCode, Guid objectId)
    {
        return host.QueryAsync<IsAuthorizedQuery, bool>(new IsAuthorizedQuery(senderId, permissionCode, EntityIds.Of(objectId)));
    }

    private static async Task AssertBrokenAsync<TRule>(AuthorizationModuleHost host, GrantRelationCommand command)
    {
        var error = await Assert.ThrowsAsync<BuisnessRuleValidationException>(() => host.ExecuteAsync(command));
        Assert.IsType<TRule>(error.BrokenRule);
    }

    private static async Task AssertBrokenAsync<TRule>(AuthorizationModuleHost host, RevokeRelationCommand command)
    {
        var error = await Assert.ThrowsAsync<BuisnessRuleValidationException>(() => host.ExecuteAsync(command));
        Assert.IsType<TRule>(error.BrokenRule);
    }
}
