using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;

// where the database of a module lives (TASK-ENG-063): one SQL Server from ConnectionStrings:Dara with a database
// Dara_<Module> per module, ConnectionStrings:<Module> replaces it for one module; the api and Dara.MigrationService
// require it, only the test hosts run the modules in memory. The schema comes only from the migrations of the modules,
// which live in Dara.MigrationService (Migrations/<Module>/) and only it applies; the api never loads them.
public static class ModuleDatabases
{
    public const string ServerConnectionName = "Dara";
    public const string DatabasePrefix = "Dara_";

    // the assembly with the migrations of every module (tools/Dara.MigrationService/Migrations/<Module>)
    public const string MigrationsAssembly = "Dara.MigrationService";

    public static bool HasServer(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(configuration.GetConnectionString(ServerConnectionName));

    // null: no server configured (the module runs in memory, test hosts only)
    public static string? ConnectionStringOf(this IModuleCompositionRoot root, IConfiguration configuration) =>
        ConnectionStringOf(configuration, root.GetModuleName());

    // module: the name of the module (Identity, Authorization, Groups, Plugins, Orchestration)
    public static string? ConnectionStringOf(IConfiguration configuration, string module)
    {
        var own = configuration.GetConnectionString(module);
        if (!string.IsNullOrWhiteSpace(own))
            return own;

        var server = configuration.GetConnectionString(ServerConnectionName);
        if (string.IsNullOrWhiteSpace(server))
            return null;

        return new SqlConnectionStringBuilder(server) { InitialCatalog = DatabasePrefix + module }.ConnectionString;
    }

    // options of a module context on SQL Server without a server, for dotnet ef (the design-time factories of
    // Dara.MigrationService) and for the tests that the migrations match the model; nothing connects with them
    public static DbContextOptions DesignTimeOptions(string module) =>
        SqlServerOptions($"Server=localhost,1433;Database={DatabasePrefix}{module};Integrated Security=False;TrustServerCertificate=True");

    // the options of a module context on SQL Server, the same as the registration of the module uses
    // (ModuleDataAccessVisitor) plus the assembly of the migrations; Dara.MigrationService builds the contexts with them
    public static DbContextOptions SqlServerOptions(string connectionString) =>
        new DbContextOptionsBuilder()
            .UseSqlServer(connectionString, sql => sql
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery)
                .MigrationsAssembly(MigrationsAssembly))
            .UseEntityIdMatchTranslation()
            .Options;

    // the name of the database of the module, for messages; null in memory
    public static string? DatabaseNameOf(this IModuleCompositionRoot root)
    {
        using var scope = root.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DbContext>();
        return context.Database.IsRelational() ? context.Database.GetDbConnection().Database : null;
    }

    // migrations applied to the database of the module (its __EFMigrationsHistory, read without the migrations, which only
    // Dara.MigrationService has); null in memory
    public static async Task<IReadOnlyList<string>?> GetAppliedMigrationsAsync(this IModuleCompositionRoot root, CancellationToken cancellationToken)
    {
        await using var scope = root.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DbContext>();
        if (!context.Database.IsRelational())
            return null;

        return (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList();
    }
}
