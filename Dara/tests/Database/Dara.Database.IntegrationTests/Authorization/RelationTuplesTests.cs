using Dara.BuildingBlocks.Application.AccessControl;
using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Authorization.Application.Access.Queries.CheckPermission;
using Dara.Modules.Authorization.Application.Access.Queries.LookupResources;
using Dara.Modules.Authorization.Application.RelationTuples.Commands.GrantRelation;
using Dara.Modules.Authorization.Application.RelationTuples.Commands.RevokeRelation;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.GetResourceRelations;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.GetSubjectRelations;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Plugins.Application.AccessControl;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Database.IntegrationTests.Authorization;

// the relations every permission is decided from, with their queries as sql
public class RelationTuplesTests(LocalDbInstance server)
{
    private static readonly Guid Panel = Guid.NewGuid();
    private static readonly Guid Phone = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Reader = Guid.NewGuid();
    private static readonly Guid Plugin = Guid.NewGuid();
    private static readonly Guid SharedPlugin = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();

    // a revocation changes one row, so a second one would keep the access
    [Fact]
    public async Task RelationIsSavedOnce()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Authorization);

        await module.AssertSecondIsRefusedAsync("IX_RelationTuples_ObjectType_ObjectId_Relation_SubjectType_SubjectId_SubjectRelation",
            services => AddAsync(services, "plugin", Plugin, "reader", "user", Reader),
            services => AddAsync(services, "plugin", Plugin, "reader", "user", Reader));
    }

    // group:{id}#member as a subject is not the group itself; no module declares such a relation yet
    [Fact]
    public async Task RelationWithEverybodyInAGroupIsSavedOnceNextToTheOneWithTheGroup()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Authorization);
        await InsertAsync("NULL");
        await InsertAsync("'member'");

        var refused = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => InsertAsync("'member'"));

        Assert.Equal(2601, refused.Number);
        Assert.Equal([["2"]], await database.ReadAsync("SELECT COUNT(*) FROM RelationTuples"));

        Task InsertAsync(string subjectRelation) => database.ExecuteAsync($"""
            INSERT RelationTuples (Id, ObjectType, ObjectId, Relation, SubjectType, SubjectId, SubjectRelation)
            VALUES (NEWID(), 'plugin', '{Plugin}', 'reader', 'group', '{Stranger}', {subjectRelation})
            """);
    }

    [Fact]
    public async Task PermissionIsFoundThroughSeveralRelations()
    {
        await using var module = await CreateSharedPluginsAsync();

        Assert.True(await CanAsync(Panel, "change_plugin", Plugin));
        Assert.True(await CanAsync(Phone, "get_plugin", Plugin));
        Assert.False(await CanAsync(Phone, "change_plugin", Plugin));
        Assert.True(await CanAsync(Panel, "get_plugin", SharedPlugin));
        Assert.False(await CanAsync(Panel, "change_plugin", SharedPlugin));
        Assert.False(await CanAsync(Stranger, "get_plugin", Plugin));

        Task<bool> CanAsync(Guid callerId, string permission, Guid pluginId) =>
            module.QueryAsync<CheckPermissionQuery, bool>(new CheckPermissionQuery(callerId, PluginsAuth.Plugin, new(permission), pluginId));
    }

    [Fact]
    public async Task ObjectsAvailableToACallerAreFound()
    {
        await using var module = await CreateSharedPluginsAsync();

        Assert.Equal(new[] { Plugin, SharedPlugin }.Order(), (await FindAsync(Panel, "get_plugin")).Order());
        Assert.Equal([Plugin], await FindAsync(Panel, "change_plugin"));
        Assert.Empty(await FindAsync(Stranger, "get_plugin"));

        Task<IReadOnlyList<Guid>> FindAsync(Guid callerId, string permission) =>
            module.QueryAsync<LookupResourcesQuery, IReadOnlyList<Guid>>(new LookupResourcesQuery(callerId, PluginsAuth.Plugin, new(permission)));
    }

    [Fact]
    public async Task RelationsOfACallerAreTheOnesOfItsClientAndAccount()
    {
        await using var module = await CreateSharedPluginsAsync();

        var relations = await module.QueryAsync<GetSubjectRelationsQuery, List<RelationTupleDto>>(new GetSubjectRelationsQuery([new("client", Panel), new("user", Owner)]));

        Assert.Equal(
        [
            new RelationTupleDto("client", Panel, "controlled_by", "user", Owner, null),
            new RelationTupleDto("plugin", Plugin, "owner", "user", Owner, null),
            new RelationTupleDto("plugin", SharedPlugin, "reader", "user", Owner, null),
            new RelationTupleDto("user", Owner, "main_panel", "client", Panel, null)
        ], relations);
    }

    [Fact]
    public async Task RelationsOfAnObjectAreListedByRelation()
    {
        await using var module = await CreateSharedPluginsAsync();

        var relations = await module.QueryAsync<GetResourceRelationsQuery, List<RelationTupleDto>>(new GetResourceRelationsQuery(Panel, PluginsAuth.Plugin, Plugin));

        Assert.Equal(
        [
            new RelationTupleDto("plugin", Plugin, "owner", "user", Owner, null),
            new RelationTupleDto("plugin", Plugin, "reader", "user", Reader, null)
        ], relations);
    }

    // the row of a relation taken back stays, and a new one with the same relation would break the unique index
    [Fact]
    public async Task RelationTakenBackIsNotReadUntilItIsGrantedAgain()
    {
        await using var module = await CreateSharedPluginsAsync();

        await module.ExecuteAsync(new RevokeRelationCommand(Panel, PluginsAuth.Plugin, Plugin, new("reader"), new ResourceType("user"), Reader));
        Assert.Equal(["owner"], await ReadRelationsAsync());

        await module.ExecuteAsync(new GrantRelationCommand(Panel, PluginsAuth.Plugin, Plugin, new("reader"), new ResourceType("user"), Reader));
        Assert.Equal(["owner", "reader"], await ReadRelationsAsync());

        async Task<IEnumerable<string>> ReadRelationsAsync() =>
            (await module.QueryAsync<GetResourceRelationsQuery, List<RelationTupleDto>>(new GetResourceRelationsQuery(Panel, PluginsAuth.Plugin, Plugin)))
                .Select(r => r.Relation);
    }

    // the owner has a panel, a phone and a plugin shared with a reader, who shares another plugin with the owner
    private async Task<SqlModule> CreateSharedPluginsAsync()
    {
        var module = await SqlModule.CreateAsync(server, ModuleSchema.Authorization);
        await module.SaveAsync(async services =>
        {
            await AddAsync(services, "user", Owner, "main_panel", "client", Panel);
            await AddAsync(services, "user", Owner, "authorized_client", "client", Phone);
            await AddAsync(services, "client", Panel, "controlled_by", "user", Owner);
            await AddAsync(services, "plugin", Plugin, "owner", "user", Owner);
            await AddAsync(services, "plugin", Plugin, "reader", "user", Reader);
            await AddAsync(services, "plugin", SharedPlugin, "owner", "user", Reader);
            await AddAsync(services, "plugin", SharedPlugin, "reader", "user", Owner);
        });
        return module;
    }

    private static async Task AddAsync(IServiceProvider services, string objectType, Guid objectId, string relation, string subjectType, Guid subjectId)
    {
        var tuple = RelationTuple.Create(services.GetRequiredService<RelationGraph>(), new ObjectReference(objectType, objectId), relation, new SubjectReference(subjectType, subjectId));
        tuple.Add(sourceSequence: 0);
        await services.GetRequiredService<DbContext>().AddAsync(tuple, TestContext.Current.CancellationToken);
    }
}
