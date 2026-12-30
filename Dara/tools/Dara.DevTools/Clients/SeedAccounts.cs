using Dara.DevTools.Environment;

namespace Dara.DevTools.Clients;

// the accounts of the seed data dev of Dara.MigrationService (DevSeeder), the ones a client of the tool signs in with;
// their one password is Seed__Accounts__Password of Dara/tools/Dara.MigrationService/.env, kept in memory only to sign
// in the panel and never printed
public static class SeedAccounts
{
    public const string SeedName = "dev";
    public const string PasswordKey = EnvKeys.AccountsPassword;

    public static IReadOnlyList<string> All { get; } = ["bob", "room-101", "alice", "carol", "dave"];

    public static string? Password(EnvFileSet env)
    {
        return env.Migrations.Get(PasswordKey);
    }
}
