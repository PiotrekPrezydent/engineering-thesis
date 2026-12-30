using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;

// how a module context uses SQL Server, the same in the api and in the program that migrates the databases
public static class ModuleDatabase
{
    // no retry on failure: a retrying strategy would wrap every save and the modules keep no own transactions that need
    // it; single queries set explicitly, so ef does not warn about it on every query with collections
    // migrationsAssembly: only the program that migrates has one, the api never migrates
    public static DbContextOptionsBuilder UseModuleDatabase(this DbContextOptionsBuilder options, string connectionString, string? migrationsAssembly = null)
    {
        return options
            .UseSqlServer(connectionString, sql => sql
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery)
                .MigrationsAssembly(migrationsAssembly))
            .UseEntityIdMatchTranslation();
    }
}
