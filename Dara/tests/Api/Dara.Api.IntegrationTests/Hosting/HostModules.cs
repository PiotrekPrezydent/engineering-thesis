using Dara.Api.Hubs.Connections;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Testing;

namespace Dara.Api.IntegrationTests.Hosting;

// the four modules of a host with what they share
public sealed record HostModules(
    InMemoryEventBus EventBus,
    ClientConnections Connections,
    MemoryFileStorage Files,
    IModuleCompositionRoot Identity,
    IModuleCompositionRoot Groups,
    IModuleCompositionRoot Plugins,
    IModuleCompositionRoot Authorization)
{
    // model: one more provider next to the dev one; without it the groups have the providers they are delivered with
    public static HostModules Create(IChatClientProvider? model = null)
    {
        var connections = new ClientConnections();
        var files = new MemoryFileStorage();
        return new HostModules(
            new InMemoryEventBus(),
            connections,
            files,
            new IdentityCompositionRoot(),
            model is null
                ? new GroupsCompositionRoot(connections)
                : new GroupsCompositionRoot(connections, [new DevChatClientProvider(), model], new ExecutionPlanGeneratorOptions()),
            new PluginsCompositionRoot { StorageHandlers = [files] },
            new AuthorizationCompositionRoot());
    }

    // the same modules with their state for the next host
    public HostModules Keep() => this with
    {
        Identity = new KeptModule(Identity),
        Groups = new KeptModule(Groups),
        Plugins = new KeptModule(Plugins),
        Authorization = new KeptModule(Authorization)
    };

    // every module has heard of everything that happened so far
    public Task WaitForEmptyQueuesAsync(CancellationToken cancellationToken) =>
        EmptyQueues.WaitUntilProcessedAsync([Identity, Groups, Plugins, Authorization], cancellationToken);
}
