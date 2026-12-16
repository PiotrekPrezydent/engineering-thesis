namespace Dara.DevTools.Environment;

// a key a part needs (or, optional, may use) in one of the three .env files
public sealed record EnvRequirement(EnvFileId File, string Key, bool Optional = false);

// the names of the keys of the three .env files the tool knows, the one place with them (never their values); the
// templates .env.example next to each file describe them
public static class EnvKeys
{
    // Dara/.env: docker compose
    public const string SaPassword = "MSSQL_SA_PASSWORD";

    // Dara/src/.env: both servers
    public const string JwtSigningKey = "Jwt__SigningKey";
    public const string ConnectionString = "ConnectionStrings__Dara";
    public const string ApiKeyProtectionKey = "Modules__Groups__ApiKeyProtection__Key";
    public const string StorageApiKey = "Storage__ApiKeys__0";

    // Dara/tools/Dara.MigrationService/.env: the seed; the password of the accounts of --seed dev is the one value the
    // tool reads, to sign in a client
    public const string ServerAdminLogin = "ServerAdminLogin";
    public const string ServerAdminEmail = "ServerAdminEmail";
    public const string ServerAdminPassword = "ServerAdminPassword";
    public const string AccountsPassword = "Seed__Accounts__Password";
    public const string GeminiApiKey = "Seed__Providers__Gemini__ApiKey";

    // Dara/.env, written by hand: the slots of real model providers of the agent run tests; the tests read them alone
    public static readonly IReadOnlyList<string> AgentTestApiKeys =
        ["AgentTests__Provider1__ApiKey", "AgentTests__Provider2__ApiKey", "AgentTests__Provider3__ApiKey"];

    public static readonly IReadOnlyList<string> Compose = [SaPassword, .. AgentTestApiKeys];
    public static readonly IReadOnlyList<string> Server = [JwtSigningKey, ConnectionString, ApiKeyProtectionKey, StorageApiKey];
    public static readonly IReadOnlyList<string> Migrations =
        [ServerAdminLogin, ServerAdminEmail, ServerAdminPassword, AccountsPassword, GeminiApiKey];

    public static IReadOnlyList<string> All => [.. Compose, .. Server, .. Migrations];

    // passwords, keys and connection strings: SecretRedactor hides their values
    public static bool IsSecret(string key)
    {
        return key.EndsWith("Password", StringComparison.OrdinalIgnoreCase)
            || key.EndsWith("Key", StringComparison.OrdinalIgnoreCase)
            || key.Contains("ApiKey", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("ConnectionStrings__", StringComparison.OrdinalIgnoreCase);
    }
}
