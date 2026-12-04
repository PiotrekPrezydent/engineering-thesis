using Dara.Api.Common.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.MigrationService;
using Dara.Modules.Authorization.Infrastructure.Schema;
using Dara.MigrationService.Seeding;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

// one run and exit (TASK-ENG-063): creates or updates the database Dara_<Module> of every module on the server of
// ConnectionStrings:Dara with the migrations of the module, inserts or updates the default file storage server
// (DefaultFileStorageServer), writes the authorization schema of all modules (ModuleAuthorization, ADR-0035), then inserts the development data (DevelopmentData) when the database of Identity has no
// account. --reset drops the five databases first. Exit code 0 when done, 1 on any
// problem. The api never migrates, it refuses to start while a migration is missing.

// the .env of the api (connection string, seed password), copied next to this program
DotEnv.Load(Path.Combine(AppContext.BaseDirectory, ".env"));

var reset = args.Contains("--reset");
var builder = Host.CreateApplicationBuilder(args.Where(a => a != "--reset").ToArray());
if (!ModuleDatabases.HasServer(builder.Configuration))
{
    Console.Error.WriteLine("No ConnectionStrings:Dara: run Dara/scripts/setup-dev.ps1, it writes the server of Dara/docker-compose.yml to the .env of the api");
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

    // the one writer of the authorization schema: the api refuses to start while the stored one differs from its code
    var schema = await AuthorizationSchemaWriter.WriteAsync(contexts.Authorization, ModuleAuthorization.Definitions, DateTime.UtcNow, cancellationToken);
    logger.LogInformation("Authorization schema: {Result}", schema);

    var storage = await DefaultFileStorageServer.EnsureAsync(contexts.Plugins, builder.Configuration, builder.Environment.IsDevelopment(), cancellationToken);
    logger.LogInformation("Default file storage server: {Result}", storage);

    if (await contexts.Identity.Users.AnyAsync(cancellationToken))
    {
        logger.LogInformation("The database has accounts, no seed (--reset starts from empty databases)");
        return 0;
    }

    var password = builder.Configuration["Seed:UserPassword"];
    if (string.IsNullOrEmpty(password) || password.Length is < 8 or > 128)
    {
        Console.Error.WriteLine("Seed__UserPassword needs 8 to 128 characters: Dara/scripts/setup-dev.ps1 fills it in Dara/src/Api/Dara.Api/.env");
        return 1;
    }

    await DevelopmentData.SeedAsync(contexts, password, cancellationToken);
    logger.LogInformation("Seeded {Count} accounts with their projections in every module: {Logins}",
        DevelopmentData.Accounts.Count, string.Join(", ", DevelopmentData.Accounts.Select(a => a.Login)));
    return 0;
}
catch (SqlException exception)
{
    Console.Error.WriteLine($"SQL Server refused: {exception.Message}");
    Console.Error.WriteLine("Is it running? From the folder Dara: docker compose --env-file src/Api/Dara.Api/.env up -d --wait");
    return 1;
}
catch (Exception exception) when (exception is not OperationCanceledException)
{
    logger.LogError(exception, "Migration or seed failed");
    return 1;
}
