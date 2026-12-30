using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;

// where the database of a module lives: ConnectionStrings:<Module>, else the database Dara_<Module> on the server of
// ConnectionStrings:Dara; the api and the migration service use the same rule
public static class ModuleConnectionStrings
{
    public const string ServerName = "Dara";
    public const string DatabasePrefix = "Dara_";

    // module: the name of the module (Identity, Authorization, Groups, Plugins)
    public static string Of(IConfiguration configuration, string module)
    {
        var own = configuration.GetConnectionString(module);
        if (!string.IsNullOrWhiteSpace(own))
            return own;

        var server = configuration.GetConnectionString(ServerName);
        if (string.IsNullOrWhiteSpace(server))
            throw new InvalidOperationException($"The module {module} has no database: set ConnectionStrings:{ServerName} or ConnectionStrings:{module}");

        return new SqlConnectionStringBuilder(server) { InitialCatalog = DatabasePrefix + module }.ConnectionString;
    }
}
