using Dara.Api.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.MigrationService.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

// one run and exit: creates or updates the database Dara_<Module> of every module on the server of
// ConnectionStrings:Dara with the migrations of the module. --reset drops the four databases first. Exit code 0 when
// done, 1 on any problem. The api never migrates.

var reset = args.Contains("--reset");
var builder = Host.CreateApplicationBuilder(args.Where(a => a != "--reset").ToArray());

// Dara/.env (connection string, seed password), copied next to this program, overrides appsettings.json
builder.Configuration.AddDotEnv(Path.Combine(AppContext.BaseDirectory, ".env"));

if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString(ModuleConnectionStrings.ServerName)))
{
    Console.Error.WriteLine("No ConnectionStrings:Dara: run Dara/scripts/setup-dev.ps1, it writes the server of Dara/docker-compose.yml to Dara/.env");
    return 1;
}

using var host = builder.Build();
var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Dara.MigrationService");
using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stopping.Cancel(); };
var cancellationToken = stopping.Token;

try
{
    await using var contexts = new ModuleContexts(builder.Configuration);
    foreach (var context in contexts.All)
    {
        var database = context.Database.GetDbConnection().Database;
        if (reset && await context.Database.EnsureDeletedAsync(cancellationToken))
            logger.LogInformation("Dropped {Database}", database);

        var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        await context.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("{Database}: {Count} migration(s) applied{List}", database, pending.Count,
            pending.Count == 0 ? "" : " (" + string.Join(", ", pending) + ")");
    }

    return 0;
}
catch (SqlException exception)
{
    Console.Error.WriteLine($"SQL Server refused: {exception.Message}");
    Console.Error.WriteLine("Is it running? From the folder Dara: docker compose --env-file .env up -d --wait");
    return 1;
}
catch (Exception exception) when (exception is not OperationCanceledException)
{
    logger.LogError(exception, "Migration failed");
    return 1;
}
