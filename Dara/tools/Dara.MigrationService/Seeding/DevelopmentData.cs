using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Domain.Schema;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Infrastructure.Users;
using Dara.Modules.Plugins.Domain.CollectionSubscribers;
using PluginsUserId = Dara.Modules.Plugins.Domain.Common.UserId;

namespace Dara.MigrationService.Seeding;

// the development data in code (TASK-ENG-063-D06): five accounts with fixed ids, written straight into the database of
// every module through its context, with the rows the modules would make from the events of a registration
// (RegisterUserCommand): Identity the user, its panel client and panel session; Authorization the relations of the
// account and its panel (identity.user#main_panel, identity.user#authorized_client, identity.client#owner; ADR-0035) and the administrator of the server for the first account;
// Plugins the collection subscriber.
// Groups and Orchestration keep nothing of an account (they learn only devices). No commands, no events, no devices,
// groups or plugins.
public static class DevelopmentData
{
    public sealed record Account(string Login, Guid UserId, Guid PanelClientId)
    {
        public string Email => $"{Login}@dara.local";
    }

    // the first one administers the server
    public static IReadOnlyList<Account> Accounts { get; } =
    [
        new("bob", Guid.Parse("0b0b0000-0000-4000-8000-000000000001"), Guid.Parse("0b0b0000-0000-4000-8000-0000000000c1")),
        new("room-101", Guid.Parse("0b0b0000-0000-4000-8000-000000000002"), Guid.Parse("0b0b0000-0000-4000-8000-0000000000c2")),
        new("alice", Guid.Parse("0b0b0000-0000-4000-8000-000000000003"), Guid.Parse("0b0b0000-0000-4000-8000-0000000000c3")),
        new("carol", Guid.Parse("0b0b0000-0000-4000-8000-000000000004"), Guid.Parse("0b0b0000-0000-4000-8000-0000000000c4")),
        new("dave", Guid.Parse("0b0b0000-0000-4000-8000-000000000005"), Guid.Parse("0b0b0000-0000-4000-8000-0000000000c5"))
    ];

    public static async Task SeedAsync(ModuleContexts contexts, string password, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var schema = ModuleAuthorization.Compile();
        var serverAdmin = schema.FindRole(AuthorizationAccessControl.ServerAdminRole)!;
        var hasher = new AspNetPasswordHasher();
        foreach (var account in Accounts)
        {
            // the domain gives the ids itself, the seed fixes them before anything refers to them
            var user = WithId(User.Register(account.Login, account.Email, password, now, hasher, new NoUsersYet()), new UserId(account.UserId));
            var panel = WithId(Client.CreatePanel(user.Id, now), new ClientId(account.PanelClientId));
            contexts.Identity.Users.Add(user);
            contexts.Identity.Clients.Add(panel);
            contexts.Identity.UserSessions.Add(UserSession.StartPanel(panel.Id, user.Id, now));

            // what IdentityCompositionRoot establishes from PanelClientCreatedDomainEvent
            contexts.Authorization.RelationTuples.Add(Tuple(schema, IdentityAccessControl.User, account.UserId, UserRelation.MainPanel.Value, IdentityAccessControl.Client, account.PanelClientId));
            contexts.Authorization.RelationTuples.Add(Tuple(schema, IdentityAccessControl.User, account.UserId, UserRelation.AuthorizedClient.Value, IdentityAccessControl.Client, account.PanelClientId));
            contexts.Authorization.RelationTuples.Add(Tuple(schema, IdentityAccessControl.Client, account.PanelClientId, ClientRelation.Owner.Value, IdentityAccessControl.User, account.UserId));
            if (account == Accounts[0])
                contexts.Authorization.RoleAssignments.Add(RoleAssignment.Assign(EntityIds.Of(account.PanelClientId), serverAdmin, RoleAssignment.AllEntities));

            // no collection is default yet on new databases
            contexts.Plugins.CollectionSubscribers.Add(CollectionSubscriber.Create(new PluginsUserId(account.UserId), []));
        }

        foreach (var context in contexts.All)
            await context.SaveChangesAsync(cancellationToken);
    }

    private static RelationTuple Tuple(CompiledSchema schema, string objectType, Guid objectId, string relation, string subjectType, Guid subjectId)
    {
        return RelationTuple.Establish(schema, objectType, EntityIds.Of(objectId), relation, subjectType, EntityIds.Of(subjectId));
    }

    private static T WithId<T>(T entity, object id) where T : class
    {
        typeof(T).GetProperty("Id")!.SetValue(entity, id);
        return entity;
    }

    // the databases are empty when the seed runs (Program checks Users)
    private sealed class NoUsersYet : IUserUniquenessChecker
    {
        public bool IsLoginTaken(string normalizedLogin) => false;
        public bool IsEmailTaken(string normalizedEmail) => false;
    }
}
