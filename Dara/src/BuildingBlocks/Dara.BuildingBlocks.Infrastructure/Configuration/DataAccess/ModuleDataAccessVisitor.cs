using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Domain.Repositories;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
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

        // a repository is registered under the one interface its aggregate has in the domain
        foreach (var repository in _referencesConfiguration.InfrastructureAssembly.GetTypes().Where(IsRepository))
            _serviceCollection.AddScoped(repository.GetInterfaces().Single(IsRepository), repository);
    }

    private static bool IsRepository(Type type) => type != typeof(IRepository) && typeof(IRepository).IsAssignableFrom(type);
}
