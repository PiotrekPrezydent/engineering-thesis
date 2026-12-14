using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.MigrationService.Persistence;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Identity.Application.AccessControl;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Infrastructure.Users.Passwords;
using Dara.Modules.Plugins.Application.AccessControl;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Subscribers;
using GroupsClientKind = Dara.Modules.Groups.Domain.Members.ClientKind;
using GroupsUserId = Dara.Modules.Groups.Domain.AgentOwners.UserId;
using IdentityClientKind = Dara.Modules.Identity.Domain.Clients.Kinds.ClientKind;
using PluginsClientId = Dara.Modules.Plugins.Domain.Common.ClientId;
using PluginsUserId = Dara.Modules.Plugins.Domain.Common.UserId;

namespace Dara.MigrationService.Seeding;

// writes the seed straight into the databases of the modules, without commands, events or the outbox: one method per
// entity or aggregate, made by the factory of its domain like in its command handler, which at once adds what the
// modules would make from its events (the projections in other modules, the relation tuples of their handlers). The
// seed makes the ids itself and returns the objects, so later seed data refers to them. SaveAsync writes everything
public sealed class SeedDatabase
{
    private readonly ModuleContexts _contexts;
    private readonly RelationGraph _graph;
    private readonly IPasswordHasher _hasher = new AspNetPasswordHasher();
    private readonly DateTime _now;

    public SeedDatabase(ModuleContexts contexts, RelationGraph graph, DateTime now)
    {
        _contexts = contexts;
        _graph = graph;
        _now = now;
    }

    // an account like RegisterUserCommandHandler: the id of the main client first, then the account, its main client
    // (named after the login) and the session of the panel; the same hasher as the api
    public User SeedUser(string login, string email, string password)
    {
        var mainClientId = new ClientId(Guid.NewGuid());
        var user = User.Register(login, email, password, mainClientId, _now, _hasher, NoUsersYet.Instance);
        _contexts.Identity.Users.Add(user);

        AddClient(Client.CreateMain(mainClientId, user.Id, user.Login, _now));
        _contexts.Identity.UserSessions.Add(UserSession.StartPanel(mainClientId, user.Id, _now));
        return user;
    }

    // a file storage server of an account; the default one takes the plugins added without a server
    // (RegisterStorageServerCommandHandler, the seed alone creates the default one)
    public FileStorageServer SeedStorageServer(User owner, string name, string serverTypeName, string url, string? authConfig,
        bool isDefault = false)
    {
        var ownerId = new PluginsUserId(owner.Id.Value);
        var server = isDefault
            ? FileStorageServer.CreateDefault(new FileStorageServerId(Guid.NewGuid()), ownerId, name, serverTypeName, url, authConfig)
            : FileStorageServer.Register(ownerId, name, serverTypeName, url, authConfig);
        _contexts.Plugins.FileStorageServers.Add(server);

        // PublishStorageServerRegisteredRelationsHandler
        AddTuples(RelationChanges.Add(PluginsAuth.StorageServer, server.Id.Value, PluginsAuth.Relations.Owner, PluginsAuth.User, owner.Id.Value));
        return server;
    }

    // a client of Identity with what its ClientRegistered gives the other modules
    private void AddClient(Client client)
    {
        _contexts.Identity.Clients.Add(client);

        // CreateMemberCommandHandler: every client is a member of Groups, the kind by the name of the enum of Identity
        _contexts.Groups.Members.Add(Member.Create(new MemberId(client.Id.Value), new GroupsUserId(client.UserId.Value),
            Enum.Parse<GroupsClientKind>(client.Kind.ToString()), client.Name));

        // AddSubscriberCommandHandler: only a plugin host subscribes to plugins
        if (client.Kind == IdentityClientKind.PluginHost)
            _contexts.Plugins.PluginSubscribers.Add(PluginSubscriber.Register(new PluginsClientId(client.Id.Value), new PluginsUserId(client.UserId.Value)));

        // PublishClientRegisteredRelationsHandler: the main client manages the account, every other one is managed by it
        var userId = client.UserId.Value;
        var clientId = client.Id.Value;
        if (client.IsMain)
        {
            AddTuples(RelationChanges.Add(IdentityAuth.User, userId, IdentityAuth.Relations.MainPanel, IdentityAuth.Client, clientId));
        }
        else
        {
            AddTuples(
                RelationChanges.Add(IdentityAuth.User, userId, IdentityAuth.Relations.AuthorizedClient, IdentityAuth.Client, clientId),
                RelationChanges.Add(IdentityAuth.Client, clientId, IdentityAuth.Relations.ControlledBy, IdentityAuth.User, userId));
        }
    }

    // like RelationTuplesChangedIntegrationEventHandler of Authorization: RelationTuple.Create checks the relation in the graph
    private void AddTuples(params RelationChange[] changes)
    {
        foreach (var change in changes)
        {
            _contexts.Authorization.RelationTuples.Add(RelationTuple.Create(_graph, change.ObjectType, change.ObjectId, change.Relation!,
                new SubjectReference(change.SubjectType!, change.SubjectId!.Value)));
        }
    }

    // the databases share no transaction, so Identity goes last: its accounts mark a finished seed (Program seeds only an
    // empty Users); a run that stops in the middle needs --reset
    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        await _contexts.Plugins.SaveChangesAsync(cancellationToken);
        await _contexts.Groups.SaveChangesAsync(cancellationToken);
        await _contexts.Authorization.SaveChangesAsync(cancellationToken);
        await _contexts.Identity.SaveChangesAsync(cancellationToken);
    }
}
