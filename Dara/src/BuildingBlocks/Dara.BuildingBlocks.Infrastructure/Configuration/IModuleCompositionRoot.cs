using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration;

public interface IModuleCompositionRoot
{
    // connectionString: the SQL Server database of the module (ModuleDatabases.ConnectionStringOf), null for an in-memory
    // database of its own (the test hosts only; the api and Dara.MigrationService require SQL Server)
    public void Initialize(IServiceCollection rootServices, IEventBus eventBus, string? connectionString = null);
    public IServiceScope CreateScope();
    
    public AsyncServiceScope CreateAsyncScope();
}

