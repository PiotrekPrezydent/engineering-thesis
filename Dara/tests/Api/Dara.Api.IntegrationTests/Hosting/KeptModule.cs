using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Api.IntegrationTests.Hosting;

// a module that already runs, given to the next host: its state in memory survives the restart of the host like a
// database would. The host that made the module disposes it
public sealed class KeptModule(IModuleCompositionRoot module) : IModuleCompositionRoot
{
    public void Initialize(IConfiguration configuration, IEventBus eventBus, IRelationGraphBuilder graphBuilder)
    {
    }

    public IServiceScope CreateScope() => module.CreateScope();

    public AsyncServiceScope CreateAsyncScope() => module.CreateAsyncScope();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
