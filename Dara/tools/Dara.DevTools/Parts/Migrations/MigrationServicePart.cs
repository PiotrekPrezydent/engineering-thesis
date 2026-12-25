using Dara.DevTools.Clients;
using Dara.DevTools.Environment;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Parts.Migrations;

// Dara.MigrationService once: the migrations of every module, the account ServerAdmin and the default file storage
// server on empty databases and, with --seed <name>, the seed data of that name (only on empty databases); --reset drops
// the databases first. It reads Dara/src/.env and its own .env (copied next to its build). The supervisor stops the
// parts that hold the databases (the api) before it and starts them after it
public sealed class MigrationServicePart : IPart
{
    public string Name => PartCatalog.Migrations;
    public PartKind Kind => PartKind.Job;
    public IReadOnlyList<string> DependsOn => [PartCatalog.SqlServer];

    public IReadOnlyList<EnvRequirement> RequiredEnv(LaunchOptions options)
    {
        List<EnvRequirement> keys =
        [
            new(EnvFileId.Server, EnvKeys.ConnectionString),
            new(EnvFileId.Server, EnvKeys.ApiKeyProtectionKey),
            new(EnvFileId.Server, EnvKeys.StorageApiKey),
            new(EnvFileId.Migrations, EnvKeys.ServerAdminLogin),
            new(EnvFileId.Migrations, EnvKeys.ServerAdminEmail),
            new(EnvFileId.Migrations, EnvKeys.ServerAdminPassword)
        ];
        if (options.Seed == SeedAccounts.SeedName)
        {
            keys.Add(new EnvRequirement(EnvFileId.Migrations, EnvKeys.AccountsPassword));
            keys.Add(new EnvRequirement(EnvFileId.Migrations, EnvKeys.GeminiApiKey, Optional: true));
        }

        return keys;
    }

    public Task<PartLaunch?> PrepareAsync(PartContext context)
    {
        var options = context.Options;
        List<string> arguments = ["run", "--project", context.Paths.MigrationServiceProject];
        List<string> own = [];
        if (options.Reset)
            own.Add("--reset");
        if (options.Seed is { } seed)
            own.AddRange(["--seed", seed]);
        if (own.Count > 0)
            arguments.AddRange(["--", .. own]);

        context.Say($"{Name}: {(options.Reset ? "empty databases" : "the databases as they are")}, " +
            $"{(options.Seed is null ? "no seed data" : $"seed data {options.Seed} (only on empty databases)")}");
        return Task.FromResult<PartLaunch?>(new PartLaunch("dotnet", arguments, context.Paths.Root, LaunchMode.Background));
    }

    public Task<HealthState> ProbeAsync(PartContext context, PartProcess? process, CancellationToken cancellationToken)
    {
        return Task.FromResult(HealthStates.OfJob(context.Supervisor.Entry(Name), process));
    }
}
