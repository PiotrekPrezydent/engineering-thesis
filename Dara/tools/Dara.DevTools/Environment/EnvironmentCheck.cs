using System.Data.Common;
using System.Text;

namespace Dara.DevTools.Environment;

// what the chosen parts need before they start: a .NET SDK 10 or newer, docker for a container, the keys of each part in its own
// .env file with their rules, the same sa password in Dara/.env and in ConnectionStrings__Dara of Dara/src/.env, free
// ports. A finding names keys and files, never a value
public static class EnvironmentCheck
{
    public const int MinSigningKeyBytes = 32;
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;
    public const string SetupFix = "run setup (Dara/scripts/setup-dev.ps1 creates the three .env files and never changes a value that is set)";

    public static IReadOnlyList<Finding> Run(EnvFileSet env, IReadOnlyCollection<EnvRequirement> required, bool needsDocker,
        IEnumerable<(string Part, int Port)> ports)
    {
        var findings = new List<Finding>();
        if (!ToolProbe.HasSdk())
            findings.Add(new Finding(true, $".NET SDK {ToolProbe.MinSdkMajor} or newer not found (dotnet --list-sdks)", $"install the .NET {ToolProbe.MinSdkMajor} SDK"));

        if (needsDocker && !ToolProbe.HasDocker())
            findings.Add(new Finding(true, "docker not found", "install Docker Desktop and start it (SQL Server runs in it, Dara/docker-compose.yml)"));

        findings.AddRange(CheckEnv(env, required));
        foreach (var (part, port) in ports)
        {
            if (ToolProbe.IsPortInUse(port))
                findings.Add(new Finding(true, $"port {port} of {part} is in use", $"stop the program on it (an IDE, another run), or down {part}"));
        }

        return findings;
    }

    // the keys of each file and their rules
    public static IReadOnlyList<Finding> CheckEnv(EnvFileSet env, IReadOnlyCollection<EnvRequirement> required)
    {
        var findings = new List<Finding>();
        foreach (var group in required.Where(r => !r.Optional).GroupBy(r => r.File))
        {
            var file = env[group.Key];
            var missing = group.Select(r => r.Key).Distinct().Where(k => !file.Has(k)).ToList();
            if (missing.Count > 0)
                findings.Add(new Finding(true, file.Exists
                    ? $"{string.Join(", ", missing)} empty or missing in {file.Name}"
                    : $"{file.Name} not found (it holds {string.Join(", ", missing)})", SetupFix));
        }

        bool Requires(string key) => required.Any(r => r.Key == key && !r.Optional);

        if (Requires(EnvKeys.JwtSigningKey) && env.Server.Get(EnvKeys.JwtSigningKey) is { } signingKey
            && Encoding.UTF8.GetByteCount(signingKey) < MinSigningKeyBytes)
            findings.Add(new Finding(true, $"{EnvKeys.JwtSigningKey} of {env.Server.Name} is shorter than {MinSigningKeyBytes} bytes", SetupFix));

        foreach (var key in new[] { EnvKeys.ServerAdminPassword, EnvKeys.AccountsPassword })
        {
            if (Requires(key) && env.Migrations.Get(key) is { Length: < MinPasswordLength or > MaxPasswordLength })
                findings.Add(new Finding(true, $"{key} of {env.Migrations.Name} needs {MinPasswordLength} to {MaxPasswordLength} characters", SetupFix));
        }

        // the classic split: SQL Server in Docker keeps the password it started with, the servers sign in with another one
        if (Requires(EnvKeys.SaPassword) && Requires(EnvKeys.ConnectionString)
            && env.Compose.Get(EnvKeys.SaPassword) is { } saPassword
            && env.Server.Get(EnvKeys.ConnectionString) is { } connectionString
            && SqlLogin(connectionString) is { User: { } user, Password: var password }
            && user.Equals("sa", StringComparison.OrdinalIgnoreCase)
            && password != saPassword)
            findings.Add(new Finding(true,
                $"{EnvKeys.ConnectionString} of {env.Server.Name} signs in as sa with another password than {EnvKeys.SaPassword} of {env.Compose.Name}",
                $"give them the same password; setup-dev.ps1 builds {EnvKeys.ConnectionString} from {EnvKeys.SaPassword} only when it is empty"));

        // the driver connects to the network addresses of the computer for localhost, compose publishes only 127.0.0.1
        if (Requires(EnvKeys.SaPassword) && Requires(EnvKeys.ConnectionString)
            && env.Server.Get(EnvKeys.ConnectionString) is { } database && NamesLocalhost(database))
            findings.Add(new Finding(true,
                $"{EnvKeys.ConnectionString} of {env.Server.Name} names localhost, SQL Server of docker compose answers only on 127.0.0.1",
                $"write 127.0.0.1 for the server in {EnvKeys.ConnectionString}, the rest stays"));

        foreach (var group in required.Where(r => r.Optional).GroupBy(r => r.File))
        {
            var file = env[group.Key];
            var keys = group.Select(r => r.Key).Distinct().ToList();
            if (keys.All(k => !file.Has(k)))
                findings.Add(new Finding(false, $"{string.Join(", ", keys)} empty in {file.Name}", "optional, written by hand (see the .env.example next to it)"));
        }

        return findings;
    }

    // the login of a connection string of SQL Server; nulls when it has none or cannot be read
    public static (string? User, string? Password) SqlLogin(string connectionString)
    {
        return Read(connectionString) is { } builder
            ? (ValueOf(builder, "User ID", "UID", "User"), ValueOf(builder, "Password", "PWD"))
            : (null, null);
    }

    private static bool NamesLocalhost(string connectionString)
    {
        if (Read(connectionString) is not { } builder
            || ValueOf(builder, "Server", "Data Source", "Address", "Addr", "Network Address") is not { } server)
            return false;

        var host = server.Split(',')[0].Trim();
        if (host.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
            host = host[4..].Trim();

        return host.ToLowerInvariant() is "localhost" or "(local)" or ".";
    }

    private static DbConnectionStringBuilder? Read(string connectionString)
    {
        try
        {
            return new DbConnectionStringBuilder { ConnectionString = connectionString };
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static string? ValueOf(DbConnectionStringBuilder builder, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (builder.TryGetValue(key, out var value) && value?.ToString() is { Length: > 0 } text)
                return text;
        }

        return null;
    }
}
