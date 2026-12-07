using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration;

// the host disposes the root at shutdown, which disposes the container of the module
public interface IModuleCompositionRoot : IAsyncDisposable
{
    // builds the services of the module; its database comes from ConnectionStrings:<Module> of the configuration
    // (empty keeps the state of the module in memory), its inbox listens to the integration events of the bus
    public void Initialize(IConfiguration configuration, IEventBus eventBus);

    public IServiceScope CreateScope();

    public AsyncServiceScope CreateAsyncScope();
}
