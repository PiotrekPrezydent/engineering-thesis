using Dara.BuildingBlocks.Domain.Repositories;
using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;

public class ModuleDataAccessVisitor : IVisitor<ModuleDataAccessConfiguration>
{
    private readonly ModuleReferencesConfiguration _referencesConfiguration;
    private readonly IServiceCollection _serviceCollection;
    private readonly string? _connectionString;

    // connectionString: the SQL Server database of the module, null for an in-memory database
    public ModuleDataAccessVisitor(ModuleReferencesConfiguration referencesConfiguration, IServiceCollection collection, string? connectionString = null)
    {
        _referencesConfiguration = referencesConfiguration;
        _serviceCollection = collection;
        _connectionString = connectionString;
    }

    public void Visit(ModuleDataAccessConfiguration instance)
    {
        _serviceCollection.AddScoped(typeof(IUnitOfWork), instance.UnitOfWork.Value);
        _serviceCollection.AddScoped(typeof(IReadModel), instance.ReadModel.Value);

        instance.ModuleContext.ExecuteGenericAction(new DbContextRegistrator(_serviceCollection, _connectionString));
        

        
        var repositories = _referencesConfiguration.InfrastructureAssembly.GetTypes().Where(e=>typeof(IRepository).IsAssignableFrom(e)).ToList();
        foreach (var repository in repositories)
        {
            var implementedInterface = repository.GetInterfaces().First();
            if(implementedInterface == typeof(IOutboxRepository) || implementedInterface == typeof(IInboxRepository))
                continue;
            
            _serviceCollection.AddScoped(implementedInterface,repository);
        }
        
    }
    
    public class DbContextRegistrator(IServiceCollection services, string? connectionString = null) : ITypeKeyAction<DbContext>
    {
        public void Execute<TType>(ITypeKey<DbContext> typeKey) where TType : DbContext
        {
            if (connectionString is null)
            {
                // a unique name, because in-memory databases of one name are shared by the process
                var databaseName = $"{typeof(TType).Name}-{Guid.NewGuid():N}";
                services.AddDbContext<TType>(options => options.UseInMemoryDatabase(databaseName));
            }
            else
            {
                // no retry on failure: a retrying strategy would wrap every save and the modules keep no own transactions
                // that need it; Id.Match(guid) of the queries becomes sql (EntityIdMatchTranslation); single queries like in
                // memory, set explicitly so ef does not warn about it on every query with collections
                services.AddDbContext<TType>(options => options
                    .UseSqlServer(connectionString, sql => sql.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery))
                    .UseEntityIdMatchTranslation()); // without the migrations, the api never migrates
            }
            
            services.AddScoped<DbContext>(sp => sp.GetRequiredService<TType>());
        }
    }
}