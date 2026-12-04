using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access.CheckAccess;
using Dara.Modules.Authorization.Application.Access.IsAuthorized;
using Dara.Modules.Authorization.Application.RoleAssignments.AssignServerAdmin;
using Dara.Modules.Authorization.Application.RoleAssignments.GetMyAssignments;
using Dara.Modules.Authorization.Application.RoleAssignments.GrantRole;
using Dara.Modules.Authorization.Application.RoleAssignments.RevokeRole;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Application.Schema.GetRoles;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Domain.RoleAssignments.Rules;
using Dara.Modules.Authorization.Domain.Schema;
using Dara.Modules.Authorization.Domain.Schema.Rules;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Authorization.Infrastructure.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Authorization.IntegrationTests;

public class AuthorizationTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheStartWritesTheSchemaInMemoryAndTheRolesComeFromIt()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);

        var roles = await host.QueryAsync<GetRolesQuery, List<RoleDto>>(new GetRolesQuery());
        var paths = await host.ReadAsync(r => r.Query<SchemaPath>().Count());

        var owner = Assert.Single(roles, r => r.Code == "test.folder#owner");
        Assert.Equal(("test.folder", "Test"), (owner.EntityType, owner.Module));
        Assert.Equal(["test.folder:edit", "test.folder:manage_access", "test.folder:read"], owner.PermissionCodes);
        Assert.Contains(roles, r => r.Code == "authorization.server#admin" && r.EntityType == "authorization.server");
        Assert.True(paths > 0);
    }

    [Fact]
    public async Task ARelationEventGivesAccessAlongThePathsAndItsRemovalTakesItAway()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var client = Guid.NewGuid();
        var other = Guid.NewGuid();
        var folder = Guid.NewGuid();
        var item = Guid.NewGuid();

        await EstablishAsync(host, TestDefinition.Owner, folder, client);
        await EstablishAsync(host, TestDefinition.InFolder, item, folder);

        Assert.True(await IsAuthorizedAsync(host, client, "test.folder:manage_access", folder));
        Assert.True(await IsAuthorizedAsync(host, client, "test.item:read", item));
        Assert.False(await IsAuthorizedAsync(host, other, "test.item:read", item));
        Assert.False(await IsAuthorizedAsync(host, client, "test.item:read", Guid.NewGuid()));

        // a repeated event changes nothing
        await EstablishAsync(host, TestDefinition.Owner, folder, client);
        Assert.Equal(1, await host.ReadAsync(r => r.Query<RelationTuple>().Count(t => t.Relation == "owner")));

        await host.EventBus.PublishAsync(TestDefinition.Owner.Removed(folder, client, DateTime.UtcNow));
        await host.WaitUntilAsync(r => !r.Query<RelationTuple>().Any(t => t.Relation == "owner"), "the owner tuple removed");
        Assert.False(await IsAuthorizedAsync(host, client, "test.item:read", item));
    }

    [Fact]
    public async Task APublicFolderIsReadByEveryClientAndEditedByNone()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var folder = Guid.NewGuid();

        await host.EventBus.PublishAsync(TestDefinition.Viewer.Established(EntityIds.Of(folder), EntityIds.All, DateTime.UtcNow));
        await host.WaitUntilAsync(r => r.Query<RelationTuple>().Any(t => t.SubjectId == EntityIds.All), "the public tuple stored");

        Assert.True(await IsAuthorizedAsync(host, Guid.NewGuid(), "test.folder:read", folder));
        Assert.False(await IsAuthorizedAsync(host, Guid.NewGuid(), "test.folder:edit", folder));
    }

    [Fact]
    public async Task ARemovedClientTakesItsTuplesAndItsAdditionalRolesAlong()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var owner = Guid.NewGuid();
        var viewer = Guid.NewGuid();
        var folder = Guid.NewGuid();
        await EstablishAsync(host, TestDefinition.Owner, folder, owner);
        await host.ExecuteAsync(new GrantRoleCommand(owner, viewer, TestDefinition.FolderViewer.Code, EntityIds.Of(folder)));
        Assert.True(await IsAuthorizedAsync(host, viewer, "test.folder:read", folder));

        await host.EventBus.PublishAsync(TestDefinition.Client.Removed(owner, DateTime.UtcNow));
        await host.EventBus.PublishAsync(TestDefinition.Client.Removed(viewer, DateTime.UtcNow));
        await host.WaitUntilAsync(r => !r.Query<RelationTuple>().Any() && !r.Query<RoleAssignment>().Any(),
            "the tuples and the additional roles of the removed clients are gone");

        Assert.False(await IsAuthorizedAsync(host, owner, "test.folder:edit", folder));
    }

    [Fact]
    public async Task AGranterGrantsAndRevokesOnlyWhatItsRolesManage()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var owner = Guid.NewGuid();
        var editor = Guid.NewGuid();
        var other = Guid.NewGuid();
        var folder = Guid.NewGuid();
        var id = EntityIds.Of(folder);
        await EstablishAsync(host, TestDefinition.Owner, folder, owner);

        await host.ExecuteAsync(new GrantRoleCommand(owner, editor, TestDefinition.FolderEditor.Code, id));
        Assert.True(await IsAuthorizedAsync(host, editor, "test.folder:edit", folder));
        Assert.False(await IsAuthorizedAsync(host, editor, "test.folder:manage_access", folder));

        await AssertBrokenAsync<GranterMustManageAccessRule>(host, new GrantRoleCommand(editor, other, TestDefinition.FolderViewer.Code, id));
        await AssertBrokenAsync<GranterMustManageAccessRule>(host, new GrantRoleCommand(owner, other, TestDefinition.FolderViewer.Code, EntityIds.Of(Guid.NewGuid())));
        await AssertBrokenAsync<RoleCannotBeAssignedTwiceRule>(host, new GrantRoleCommand(owner, editor, TestDefinition.FolderEditor.Code, id));
        await AssertBrokenAsync<GlobalRoleIsAssignedOnlyAutomaticallyRule>(host, new GrantRoleCommand(owner, other, TestDefinition.FolderViewer.Code, EntityIds.All));
        await AssertBrokenAsync<RoleMustExistRule>(host, new GrantRoleCommand(owner, other, "test.folder#nobody", id));

        await AssertBrokenAsync<GranterMustManageAccessRule>(host, new RevokeRoleCommand(editor, editor, TestDefinition.FolderEditor.Code, id));
        await host.ExecuteAsync(new RevokeRoleCommand(owner, editor, TestDefinition.FolderEditor.Code, id));
        Assert.False(await IsAuthorizedAsync(host, editor, "test.folder:edit", folder));
        await AssertBrokenAsync<RoleMustBeAssignedRule>(host, new RevokeRoleCommand(owner, editor, TestDefinition.FolderEditor.Code, id));
    }

    [Fact]
    public async Task AnAdditionalRoleOfAFolderPassesToItsItems()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var owner = Guid.NewGuid();
        var reader = Guid.NewGuid();
        var folder = Guid.NewGuid();
        var item = Guid.NewGuid();
        await EstablishAsync(host, TestDefinition.Owner, folder, owner);
        await EstablishAsync(host, TestDefinition.InFolder, item, folder);

        await host.ExecuteAsync(new GrantRoleCommand(owner, reader, TestDefinition.FolderViewer.Code, EntityIds.Of(folder)));

        var check = await host.QueryAsync<CheckAccessQuery, AccessCheckDto>(new CheckAccessQuery(reader, "test.item:read", EntityIds.Of(item)));
        var mine = await host.QueryAsync<GetMyAssignmentsQuery, List<RoleAssignmentDto>>(new GetMyAssignmentsQuery(reader));

        Assert.True(check.Allowed);
        Assert.Contains("test.item#folder test.folder with role test.folder#viewer", check.Via);
        var assignment = Assert.Single(mine);
        Assert.Equal(("test.folder#viewer", "test.folder", EntityIds.Of(folder)), (assignment.RoleCode, assignment.ObjectType, assignment.ObjectId));
        Assert.Equal(["test.folder:read"], assignment.PermissionCodes);
    }

    [Fact]
    public async Task TheServerAdminGrantsAndRevokesEveryRoleOnEveryEntity()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var admin = Guid.NewGuid();
        var other = Guid.NewGuid();
        var folder = EntityIds.Of(Guid.NewGuid());

        await host.ExecuteAsync(new AssignServerAdminCommand(admin));
        await host.ExecuteAsync(new AssignServerAdminCommand(admin));
        await host.ExecuteAsync(new GrantRoleCommand(admin, other, TestDefinition.FolderOwner.Code, folder));

        Assert.Equal(1, await host.ReadAsync(r => r.Query<RoleAssignment>().Count(a => a.RoleCode == "authorization.server#admin")));
        Assert.True(await host.QueryAsync<IsAuthorizedQuery, bool>(new IsAuthorizedQuery(other, "test.folder:manage_access", folder)));
        await host.ExecuteAsync(new RevokeRoleCommand(admin, other, TestDefinition.FolderOwner.Code, folder));
        Assert.False(await host.QueryAsync<IsAuthorizedQuery, bool>(new IsAuthorizedQuery(other, "test.folder:manage_access", folder)));
    }

    [Fact]
    public async Task TheWriterStoresANewSchemaOnceAndRemovesWhatItNoLongerDeclares()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var definitions = new IModuleAuthorizationDefinition[] { host.Root.AuthorizationDefinition, TestDefinition.Instance };
        await using var context = new AuthorizationContext(new DbContextOptionsBuilder<AuthorizationContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var schema = SchemaCompiler.Compile(AuthorizationSchemaDefinitions.ToModel(definitions));

        var created = await AuthorizationSchemaWriter.WriteAsync(context, definitions, DateTime.UtcNow, Token);
        context.RelationTuples.Add(RelationTuple.Establish(schema, "test.folder", "f", "viewer", "test.client", "c"));
        context.RelationTuples.Add(RelationTuple.Establish(schema, "test.folder", "f", "owner", "test.client", "c"));
        await context.SaveChangesAsync(Token);
        var unchanged = await AuthorizationSchemaWriter.WriteAsync(context, definitions, DateTime.UtcNow, Token);
        var updated = await AuthorizationSchemaWriter.WriteAsync(context,
            [host.Root.AuthorizationDefinition, new TestDefinition([TestDefinition.Owner, TestDefinition.InFolder])], DateTime.UtcNow, Token);

        Assert.Equal(SchemaWriteOutcome.Created, created.Outcome);
        Assert.Equal(SchemaWriteOutcome.Unchanged, unchanged.Outcome);
        Assert.Equal((SchemaWriteOutcome.Updated, 1), (updated.Outcome, updated.RemovedTuples));
        Assert.Equal(["owner"], context.RelationTuples.Select(t => t.Relation).ToList());
    }

    [Fact]
    public async Task AHostWhoseModulesDeclareAnotherSchemaRefusesToStart()
    {
        await using var host = await AuthorizationModuleHost.StartAsync(Token);
        var services = new ServiceCollection()
            .AddSingleton(host.Root.AuthorizationDefinition)
            .AddSingleton<IModuleAuthorizationDefinition>(new TestDefinition([TestDefinition.Owner]))
            .BuildServiceProvider();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new AuthorizationSchemaStartup(host.Root, services, writesSchema: false).StartingAsync(Token));

        Assert.Contains("run Dara.MigrationService first", error.Message);
    }

    private static async Task EstablishAsync(AuthorizationModuleHost host, RelationDefinition relation, Guid objectId, Guid subjectId)
    {
        await host.EventBus.PublishAsync(relation.Established(objectId, subjectId, DateTime.UtcNow));
        var objectKey = EntityIds.Of(objectId);
        var subjectKey = EntityIds.Of(subjectId);
        await host.WaitUntilAsync(r => r.Query<RelationTuple>().Any(t => t.ObjectId == objectKey && t.Relation == relation.Name && t.SubjectId == subjectKey),
            $"{relation.ObjectType.Code}#{relation.Name} stored");
    }

    private static Task<bool> IsAuthorizedAsync(AuthorizationModuleHost host, Guid senderId, string permissionCode, Guid objectId)
    {
        return host.QueryAsync<IsAuthorizedQuery, bool>(new IsAuthorizedQuery(senderId, permissionCode, EntityIds.Of(objectId)));
    }

    private static async Task AssertBrokenAsync<TRule>(AuthorizationModuleHost host, GrantRoleCommand command)
    {
        var error = await Assert.ThrowsAsync<BuisnessRuleValidationException>(() => host.ExecuteAsync(command));
        Assert.IsType<TRule>(error.BrokenRule);
    }

    private static async Task AssertBrokenAsync<TRule>(AuthorizationModuleHost host, RevokeRoleCommand command)
    {
        var error = await Assert.ThrowsAsync<BuisnessRuleValidationException>(() => host.ExecuteAsync(command));
        Assert.IsType<TRule>(error.BrokenRule);
    }
}
