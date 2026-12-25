using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;

public class DbContextRegistrator(IServiceCollection services, string? connectionString) : ITypeKeyAction<DbContext>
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
