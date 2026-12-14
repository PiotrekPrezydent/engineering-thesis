using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dara.MigrationService.Persistence;

// the options of the module contexts on SQL Server with the migrations of this project; the api registers the same
// contexts without the migrations (ModuleDataAccessVisitor), so only this program applies them
public static class MigrationDatabases
{
    // the assembly with the migrations of every module (Migrations/<Module>)
    public const string MigrationsAssembly = "Dara.MigrationService";

    public static DbContextOptions SqlServerOptions(string connectionString) =>
        new DbContextOptionsBuilder()
            .UseSqlServer(connectionString, sql => sql
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery)
                .MigrationsAssembly(MigrationsAssembly))
            .UseEntityIdMatchTranslation()
            .Options;

    // options without a server for dotnet ef (the factories of DesignTime/); nothing connects with them
    public static DbContextOptions DesignTimeOptions(string module) =>
        SqlServerOptions($"Server=localhost,1433;Database={ModuleConnectionStrings.DatabasePrefix}{module};Integrated Security=False;TrustServerCertificate=True");
}
