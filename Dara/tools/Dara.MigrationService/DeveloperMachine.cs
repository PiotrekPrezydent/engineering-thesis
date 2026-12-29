using System.Data.Common;
using Dara.MigrationService.Persistence;

namespace Dara.MigrationService;

// --reset drops the databases and --seed adds accounts with a known password: both are for the machine of a developer
public static class DeveloperMachine
{
    // null when the run may go on
    public static string? RefusalOf(RunArguments run, string environment, IEnumerable<DbConnection> databases)
    {
        if (run.Force || (!run.Reset && run.SeedName is null))
            return null;

        if (!environment.Equals(Environments.Development, StringComparison.OrdinalIgnoreCase))
            return $"--reset and --seed run only in the environment Development, not in {environment} (--force runs them anyway)";

        var remote = databases.FirstOrDefault(d => !LocalServer.Is(d.DataSource));
        return remote is null
            ? null
            : $"--reset and --seed run only on a server of this machine, not on {remote.DataSource} of {remote.Database} (--force runs them anyway)";
    }
}
