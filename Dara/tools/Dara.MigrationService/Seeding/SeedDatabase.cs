using Dara.BuildingBlocks.Application.Secrets;
using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.MigrationService.Persistence;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Groups.Application.AccessControl;
using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Identity.Application.AccessControl;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Infrastructure.Users.Passwords;
using Dara.Modules.Identity.Infrastructure.UserSessions;
using Dara.Modules.Plugins.Application.AccessControl;
using Dara.Modules.Plugins.Application.FileStorageServers;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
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
    private readonly ISecretProtector _protector;
    private readonly IPasswordHasher _hasher = new AspNetPasswordHasher(new IdentityOptions());
    private readonly DateTime _now;

    // what the seed made so far, for the methods that need it; keyed by the guid of the client or the account
    private readonly Dictionary<Guid, Client> _mainClients = [];
    private readonly Dictionary<Guid, Member> _members = [];
    private readonly Dictionary<Guid, PluginSubscriber> _subscribers = [];
    private readonly Dictionary<Guid, AgentOwner> _agentOwners = [];
    private readonly List<Plugin> _plugins = [];

    // protector: with the keys of the api, which reads the secrets of the seed
    public SeedDatabase(ModuleContexts contexts, RelationGraph graph, ISecretProtector protector, DateTime now)
    {
        _contexts = contexts;
        _graph = graph;
        _protector = protector;
        _now = now;
    }

    // an account like RegisterUserCommandHandler: the id of the main client first, then the account, its main client
    // (named after the login) and the session of the panel; the same hasher as the api
    public User SeedUser(string login, string email, string password)
    {
        var mainClientId = new ClientId(Guid.NewGuid());
        var user = User.Register(login, email, password, mainClientId, _now, _hasher, NoUsersYet.Instance);
        _contexts.Identity.Users.Add(user);

        var mainClient = Client.CreateMain(mainClientId, user.Id, user.Login, _now);
        _mainClients.Add(user.Id.Value, mainClient);
        AddClient(mainClient);
        _contexts.Identity.UserSessions.Add(UserSession.StartPanel(mainClientId, user.Id, _now));
        return user;
    }

    // the client of the panel of an account, the member that stands for the account in groups
    public Client MainClientOf(User user) => _mainClients[user.Id.Value];

    // another client of an account, like RegisterClientCommandHandler after the registration code; without a name it
    // gets the label of its device type with a number. Its session is signed out (nobody has its first token), so its app
    // signs in later with a login code from the panel
    public Client SeedClient(User user, IdentityClientKind kind, ClientDeviceType deviceType, string? name = null)
    {
        var sameTypeCount = _contexts.Identity.Clients.Local.Count(c => c.UserId == user.Id && c.DeviceType == deviceType);
        var client = Client.Register(user.Id, kind, deviceType, name, sameTypeCount, _now);
        AddClient(client);

        var session = UserSession.StartWithTokens(client.Id, user.Id, new RefreshTokenFactory().Create().Hash, _now,
            new IdentityOptions().RefreshTokenLifetime);
        session.SignOut(_now);
        _contexts.Identity.UserSessions.Add(session);
        return client;
    }

    // a file storage server of an account; the default one takes the plugins added without a server
    // (RegisterStorageServerCommandHandler, the seed alone creates the default one)
    public FileStorageServer SeedStorageServer(User owner, string name, string serverTypeName, string url, string? authConfig,
        bool isDefault = false)
    {
        var ownerId = new PluginsUserId(owner.Id.Value);
        var id = new FileStorageServerId(Guid.NewGuid());
        var encrypted = _protector.ProtectAuthConfig(ownerId, id, authConfig);
        var server = isDefault
            ? FileStorageServer.CreateDefault(id, ownerId, name, serverTypeName, url, encrypted)
            : FileStorageServer.Register(id, ownerId, name, serverTypeName, url, encrypted);
        _contexts.Plugins.FileStorageServers.Add(server);

        // PublishStorageServerRegisteredRelationsHandler
        AddTuples(RelationChanges.Add(PluginsAuth.StorageServer, server.Id.Value, PluginsAuth.Relations.Owner, PluginsAuth.User, owner.Id.Value));
        return server;
    }

    // a plugin like AddPluginCommandHandler, without the upload: the file of the release must already be on the server
    // (e.g. a plugin of the build of Dara.Storage.Api); contents as the reader of Plugins reads them from the .dll
    public Plugin SeedPlugin(FileStorageServer server, User owner, string name, string? description, AssemblyContents contents,
        IReadOnlyList<MethodDocumentation>? documentation = null)
    {
        var ownerId = new PluginsUserId(owner.Id.Value);
        var ownerPlugins = _plugins.Where(p => p.ServerId == server.Id && p.OwnerId == ownerId).ToList();
        var plugin = Plugin.Create(server, ownerId, ownerPlugins, name, description, contents, _now, documentation);
        _plugins.Add(plugin);
        _contexts.Plugins.Plugins.Add(plugin);

        // PublishPluginCreatedRelationsHandler
        AddTuples(
            RelationChanges.Add(PluginsAuth.Plugin, plugin.Id.Value, PluginsAuth.Relations.Owner, PluginsAuth.User, owner.Id.Value),
            RelationChanges.Add(PluginsAuth.Plugin, plugin.Id.Value, PluginsAuth.Relations.Parent, PluginsAuth.StorageServer, server.Id.Value));
        return plugin;
    }

    // an installation like InstallPluginCommandHandler, only on a plugin host; its app installs the target release and
    // confirms it, and only then Groups learns its tools
    public PluginInstallation SeedInstallation(Client client, Plugin plugin)
    {
        var subscriber = _subscribers.GetValueOrDefault(client.Id.Value)
            ?? throw new InvalidOperationException($"The client {client.Name} is not a plugin host of the seed");
        var installation = PluginInstallation.Create(subscriber, plugin);
        _contexts.Plugins.PluginInstallations.Add(installation);

        // PublishPluginInstallationCreatedRelationsHandler
        AddTuples(RelationChanges.Add(PluginsAuth.PluginInstallation, installation.Id.Value, PluginsAuth.Relations.Subscriber,
            PluginsAuth.Subscriber, client.Id.Value));
        return installation;
    }

    // a key of a model provider like AddApiKeyCommandHandler, encrypted for its account
    public ApiKey SeedApiKey(User owner, string name, string providerName, string key)
    {
        var agentOwner = AgentOwnerOf(owner);
        var id = new ApiKeyId(Guid.NewGuid());
        return agentOwner.AddApiKey(id, name, providerName, _protector.ProtectApiKey(agentOwner.Id, id, key));
    }

    // an agent configuration like AddAgentConfigurationCommandHandler; without a key for a local server or an account that adds its key later
    public AgentConfiguration SeedAgentConfiguration(User owner, string name, string providerName, string modelName,
        ApiKey? apiKey = null, Uri? endpoint = null, string? systemPrompt = null)
    {
        return AgentOwnerOf(owner).AddConfiguration(name, providerName, modelName, apiKey?.Id, endpoint, systemPrompt);
    }

    // a group like CreateGroupCommandHandler, owned by a client, and ChooseGroupAgentCommandHandler by its owner: the
    // agent is a configuration of the account of the owner
    public Group SeedGroup(Client owner, string name, AgentConfiguration? agent = null)
    {
        var group = Group.Create(new MemberId(owner.Id.Value), name, _now);
        _contexts.Groups.Groups.Add(group);

        // PublishGroupCreatedRelationsHandler
        AddTuples(
            RelationChanges.Add(GroupsAuth.Group, group.Id.Value, GroupsAuth.Relations.Owner, GroupsAuth.Member, owner.Id.Value),
            RelationChanges.Add(GroupsAuth.Group, group.Id.Value, GroupsAuth.Relations.Member, GroupsAuth.Member, owner.Id.Value));

        if (agent is not null)
            group.ChooseAgent(group.OwnerId, _agentOwners.GetValueOrDefault(owner.UserId.Value), agent.Id);

        return group;
    }

    // a client joins a group with its join code, like JoinGroupCommandHandler
    public void SeedGroupMember(Group group, Client client)
    {
        group.Join(_members[client.Id.Value], group.JoinCode.Value, _now);

        // PublishMemberJoinedGroupRelationsHandler
        AddTuples(RelationChanges.Add(GroupsAuth.Group, group.Id.Value, GroupsAuth.Relations.Member, GroupsAuth.Member, client.Id.Value));
    }

    // a client of Identity with what its ClientRegistered gives the other modules
    private void AddClient(Client client)
    {
        _contexts.Identity.Clients.Add(client);

        // CreateMemberCommandHandler: every client is a member of Groups, the kind by the name of the enum of Identity
        var member = Member.Create(new MemberId(client.Id.Value), new GroupsUserId(client.UserId.Value),
            Enum.Parse<GroupsClientKind>(client.Kind.ToString()), client.Name);
        _members.Add(client.Id.Value, member);
        _contexts.Groups.Members.Add(member);

        // AddSubscriberCommandHandler: only a plugin host subscribes to plugins
        if (client.Kind == IdentityClientKind.PluginHost)
        {
            var subscriber = PluginSubscriber.Register(new PluginsClientId(client.Id.Value), new PluginsUserId(client.UserId.Value));
            _subscribers.Add(client.Id.Value, subscriber);
            _contexts.Plugins.PluginSubscribers.Add(subscriber);
        }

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

    // the agent owner appears with the first key or configuration of an account, like in the handlers of Groups
    private AgentOwner AgentOwnerOf(User user)
    {
        if (!_agentOwners.TryGetValue(user.Id.Value, out var owner))
        {
            owner = AgentOwner.Create(new GroupsUserId(user.Id.Value));
            _agentOwners.Add(user.Id.Value, owner);
            _contexts.Groups.AgentOwners.Add(owner);
        }

        return owner;
    }

    // like RelationTuplesChangedIntegrationEventHandler of Authorization: RelationTuple.Create checks the relation in the graph
    private void AddTuples(params RelationChange[] changes)
    {
        foreach (var change in changes)
        {
            var tuple = RelationTuple.Create(_graph, change.ObjectType, change.ObjectId, change.Relation!,
                new SubjectReference(change.SubjectType!, change.SubjectId!.Value));
            tuple.Add(sourceSequence: 0);
            _contexts.Authorization.RelationTuples.Add(tuple);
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
