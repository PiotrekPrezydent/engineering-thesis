using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration;

// the host disposes the root at shutdown, which disposes the container of the module
public interface IModuleCompositionRoot : IAsyncDisposable
{
    // Identity, Groups, Plugins or Authorization: its settings, database, logs and health check carry this name
    public string ModuleName { get; }

    // builds the services of the module; its database is the one ModuleConnectionStrings finds in the configuration, its
    // inbox listens to the integration events of the bus; its resources, relations and permissions go to the graph builder
    public void Initialize(IConfiguration configuration, IEventBus eventBus, IRelationGraphBuilder graphBuilder);

    public IServiceScope CreateScope();

    public AsyncServiceScope CreateAsyncScope();
}
