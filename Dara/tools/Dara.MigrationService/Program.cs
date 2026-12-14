using Dara.Api.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.MigrationService.Persistence;
using Dara.MigrationService.Seeding;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

// one run and exit: creates or updates the database Dara_<Module> of every module on the server of
// ConnectionStrings:Dara with the migrations of the module, then seeds an empty database with the account ServerAdmin
// and the default file storage server (DefaultSeed); a database with accounts only gets the address and the key of
// that server updated. --reset drops the four databases first. Exit code 0 when done, 1 on any problem. The api never
// migrates.

var reset = args.Contains("--reset");
var builder = Host.CreateApplicationBuilder(args.Where(a => a != "--reset").ToArray());

// Dara/.env (connection string, seed password), copied next to this program, overrides appsettings.json
builder.Configuration.AddDotEnv(Path.Combine(AppContext.BaseDirectory, ".env"));

if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString(ModuleConnectionStrings.ServerName)))
{
    Console.Error.WriteLine("No ConnectionStrings:Dara: run Dara/scripts/setup-dev.ps1, it writes the server of Dara/docker-compose.yml to Dara/.env");
    return 1;
}

// before anything is written
var defaultSeed = DefaultSeedSettings.Read(builder.Configuration, out var seedProblems);
if (defaultSeed is null)
{
    foreach (var problem in seedProblems)
        Console.Error.WriteLine(problem);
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

    if (await contexts.Identity.Users.AnyAsync(cancellationToken))
    {
        var server = await DefaultSeed.UpdateStorageServerAsync(contexts.Plugins, defaultSeed, cancellationToken);
        logger.LogInformation("The database has accounts, no seed (--reset starts from empty databases); default file storage server: {Result}", server);
        return 0;
    }

    var seed = new SeedDatabase(contexts, SeedRelationGraph.Build(), DateTime.UtcNow);
    var serverAdmin = DefaultSeed.Seed(seed, defaultSeed);
    await seed.SaveAsync(cancellationToken);
    logger.LogInformation("Seeded the account {Login} and the default file storage server it owns", serverAdmin.Login);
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
    logger.LogError(exception, "Migration or seed failed");
    return 1;
}
