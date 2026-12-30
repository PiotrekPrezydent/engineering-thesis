using System.Reflection;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Domain.Repositories;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;

public static class DataAccessRegistration
{
    // the context of the module, also as its read model and as the DbContext of the queues; its unit of work and repositories
    public static IServiceCollection AddModuleDataAccess<TContext>(this IServiceCollection services, Assembly infrastructure,
        Action<DbContextOptionsBuilder> database) where TContext : DbContext, IReadModel
    {
        services.AddDbContext<TContext>(database);
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<TContext>());
        services.AddScoped<IReadModel>(sp => sp.GetRequiredService<TContext>());
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // a repository is registered under the one interface its aggregate has in the domain
        foreach (var repository in infrastructure.GetTypes().Where(IsRepository))
            services.AddScoped(repository.GetInterfaces().Single(IsRepository), repository);

        return services;
    }

    private static bool IsRepository(Type type) => type != typeof(IRepository) && typeof(IRepository).IsAssignableFrom(type);
}
