using Dara.Api.Configuration;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Secrets;
using Dara.MigrationService;
using Dara.MigrationService.Accounts;
using Dara.MigrationService.Persistence;
using Dara.MigrationService.Queues;
using Dara.MigrationService.Secrets;
using Dara.MigrationService.Seeding;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

// one run and exit: creates or updates the database Dara_<Module> of every module on the server of
// ConnectionStrings:Dara with the migrations of the module, encrypts the saved secrets with the current key where they
// still have an earlier one or an earlier format (SecretUpdate), then seeds an empty database with the account ServerAdmin
// and the default file storage server (DefaultSeed) and, with --seed <name>, the seed data of that name (Seeders); a
// database with accounts only gets the address and the key of that server updated. --reset drops the four databases
// first. --reset and --seed run only in the environment Development and on servers of this machine, unless --force is
// given.
// Two options do none of that, also while the api runs: --add-user <login> --email <address> adds an account, its password
// comes from the console (AccountRegistration); --retry-parked puts the parked messages of the modules back into their
// queues. Exit code 0 when done, 1 on any problem. The api never migrates.

var run = RunArguments.Parse(args, out var wrongArguments);
if (run is null)
    return Refused(wrongArguments!);

var builder = Host.CreateApplicationBuilder(run.HostArguments);

// both copied next to this program, both override appsettings.json: Dara/src/.env of the servers (connection string,
// key of the keys of model providers, key of the file storage server) as src.env, then the own .env of the seed
// (ServerAdmin, passwords and keys of the seed data), which wins
builder.Configuration.AddDotEnv(Path.Combine(AppContext.BaseDirectory, "src.env"));
builder.Configuration.AddDotEnv(Path.Combine(AppContext.BaseDirectory, ".env"));

if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString(ModuleConnectionStrings.ServerName)))
    return Refused("No ConnectionStrings:Dara: run Dara/scripts/setup-dev.ps1, it writes the server of Dara/docker-compose.yml to Dara/src/.env");

using var host = builder.Build();
var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Dara.MigrationService");

using var stopping = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stopping.Cancel(); };
var cancellationToken = stopping.Token;

try
{
    await using var contexts = new ModuleContexts(builder.Configuration);
    if (run.RetryParked)
        return await RetryParkedAsync(contexts);

    return run.NewAccount is { } account
        ? await AddAccountAsync(contexts, account)
        : await MigrateAndSeedAsync(contexts);
}
catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
{
    return Refused("Stopped before the end");
}
// errors from this severity up end the connection, below it the server is there and its message says enough
catch (SqlException exception) when (exception.Class >= 20)
{
    return Refused($"No connection to SQL Server: {exception.Message}{Environment.NewLine}" +
        "Is it running? From the folder Dara: docker compose --env-file .env up -d --wait");
}
catch (SqlException exception)
{
    return Refused($"SQL Server refused: {exception.Message}");
}
catch (Exception exception)
{
    logger.LogError(exception, "The run failed");
    return 1;
}

async Task<int> RetryParkedAsync(ModuleContexts contexts)
{
    var returned = await ParkedMessages.RetryAsync(contexts, logger, cancellationToken);
    logger.LogInformation("{Count} parked message(s) put back into their queues", returned);
    return 0;
}

async Task<int> AddAccountAsync(ModuleContexts contexts, NewAccount account)
{
    if ((await contexts.Identity.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
        return Refused("The databases are not ready: run this program without --add-user first");

    var (password, problem) = await PasswordInput.ReadAsync(cancellationToken);
    if (password is null)
        return Refused(problem!);

    try
    {
        await AccountRegistration.RegisterAsync(account, password, builder.Configuration);
    }
    catch (BusinessRuleValidationException exception)
    {
        return Refused(exception.Message);
    }

    logger.LogInformation("Added the account {Login}", account.Login);
    return 0;
}

async Task<int> MigrateAndSeedAsync(ModuleContexts contexts)
{
    // the whole configuration of the seed is checked before anything is written
    var seeder = run.SeedName is null ? null : Seeders.Find(run.SeedName);
    if (run.SeedName is not null && seeder is null)
        return Refused($"No seed data {run.SeedName}: {string.Join(", ", Seeders.All.Select(s => s.Name))}");

    var defaultSeed = DefaultSeedSettings.Read(builder.Configuration, out var defaultProblems);
    var problems = defaultProblems.ToList();
    if (seeder is not null)
        problems.AddRange(seeder.ReadSettings(builder.Configuration, logger));

    var keys = KeysOf(builder.Configuration, problems);
    if (defaultSeed is null || keys is null || problems.Count > 0)
        return Refused(string.Join(Environment.NewLine, problems));

    if ((run.Reset || seeder is not null) && !run.Force && RefusalOf(contexts) is { } refusal)
        return Refused(refusal);

    foreach (var context in contexts.All)
    {
        var database = context.Database.GetDbConnection().Database;
        if (run.Reset && await context.Database.EnsureDeletedAsync(cancellationToken))
            logger.LogInformation("Dropped {Database}", database);

        var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        await context.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("{Database}: {Count} migration(s) applied{List}", database, pending.Count,
            pending.Count == 0 ? "" : " (" + string.Join(", ", pending) + ")");
    }

    var protector = new AesGcmSecretProtector(keys);
    var secrets = new SecretUpdate(keys, protector, logger);
    var apiKeys = await secrets.UpdateApiKeysAsync(contexts.Groups, cancellationToken);
    var servers = await secrets.UpdateStorageServersAsync(contexts.Plugins, cancellationToken);
    logger.LogInformation("Saved secrets encrypted with the key version {Version} now: {ApiKeys} api key(s), credentials of {Servers} file storage server(s)",
        keys.CurrentVersion, apiKeys, servers);

    if (await contexts.Identity.Users.AnyAsync(cancellationToken))
    {
        var server = await DefaultSeed.UpdateStorageServerAsync(contexts.Plugins, defaultSeed, protector, cancellationToken);
        logger.LogInformation("The database has accounts, no seed (--reset starts from empty databases); default file storage server: {Result}", server);
        return 0;
    }

    var seed = new SeedDatabase(contexts, SeedRelationGraph.Build(), protector, DateTime.UtcNow);
    var serverAdmin = DefaultSeed.Seed(seed, defaultSeed);
    if (seeder is not null)
        Seeders.Run(seeder, seed);

    await seed.SaveAsync(cancellationToken);
    logger.LogInformation("Seeded the account {Login} with the default file storage server{Data}", serverAdmin.Login,
        seeder is null ? "" : $" and the seed data {seeder.Name}");
    return 0;
}

// --reset drops the databases and --seed adds accounts with a known password: both are for the machine of a developer
string? RefusalOf(ModuleContexts contexts)
{
    var environment = host.Services.GetRequiredService<IHostEnvironment>();
    if (!environment.IsDevelopment())
        return $"--reset and --seed run only in the environment Development, not in {environment.EnvironmentName} (--force runs them anyway)";

    var remote = contexts.All.Select(c => c.Database.GetDbConnection()).FirstOrDefault(c => !LocalServer.Is(c.DataSource));
    return remote is null
        ? null
        : $"--reset and --seed run only on a server of this machine, not on {remote.DataSource} of {remote.Database} (--force runs them anyway)";
}

static int Refused(string problem)
{
    Console.Error.WriteLine(problem);
    return 1;
}

// the keys of the api, so it opens what is encrypted here; null with a problem that names the wrong setting, never its value
static SecretKeyRing? KeysOf(IConfiguration configuration, List<string> problems)
{
    try
    {
        return new SecretKeyRing(SecretProtectionOptions.Read(configuration));
    }
    catch (InvalidOperationException exception)
    {
        problems.Add($"{exception.Message} (Modules__Groups__ApiKeyProtection__Key of Dara/src/.env, scripts/setup-dev.ps1 writes one)");
        return null;
    }
}
