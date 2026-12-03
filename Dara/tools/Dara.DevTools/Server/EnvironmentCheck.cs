using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text;

namespace Dara.DevTools.Server;

// a problem found before the start of the server and how to fix it; a blocking one stops the start
public sealed record Finding(bool Blocks, string Problem, string Fix);

// what the server needs to start (Dara.Api: JwtOptions, the seed, the port of the http profile), checked before it runs
public static class EnvironmentCheck
{
    public const int MinSigningKeyBytes = 32;
    public const string SetupFix = "run Dara/scripts/setup-dev.ps1 (it never changes existing values)";

    // withSeed: the server starts with the default seed, which reads Seed__UserPassword and Seed__AgentApiKey
    public static IReadOnlyList<Finding> Run(DevPaths paths, bool withSeed)
    {
        var findings = new List<Finding>();
        if (!HasSdk10())
            findings.Add(new Finding(true, ".NET SDK 10 not found (dotnet --list-sdks)", "install the .NET 10 SDK"));

        findings.AddRange(CheckEnv(EnvFile.Read(paths.EnvFile), withSeed));
        if (IsPortInUse(DevPaths.ServerPort))
            findings.Add(new Finding(true, $"port {DevPaths.ServerPort} is in use", "stop the other server (run-api.ps1, an IDE) and start again"));

        return findings;
    }

    // the rules of .env; null means there is no file
    public static IReadOnlyList<Finding> CheckEnv(IReadOnlyDictionary<string, string>? env, bool withSeed)
    {
        if (env is null)
            return [new Finding(true, "Dara/src/Api/Dara.Api/.env not found", SetupFix)];

        var findings = new List<Finding>();
        if (Encoding.UTF8.GetByteCount(env.GetValueOrDefault("Jwt__SigningKey", "")) < MinSigningKeyBytes)
            findings.Add(new Finding(true, $"Jwt__SigningKey is empty or shorter than {MinSigningKeyBytes} bytes", SetupFix));

        if (!withSeed)
            return findings;

        var password = env.GetValueOrDefault("Seed__UserPassword", "");
        if (password.Length is < 8 or > 128)
            findings.Add(new Finding(true, "Seed__UserPassword needs 8 to 128 characters for the default seed", SetupFix));

        if (string.IsNullOrEmpty(env.GetValueOrDefault("Seed__AgentApiKey")))
            findings.Add(new Finding(false, "Seed__AgentApiKey is empty", "the dev provider plans '/prompt <tool> <json>' without a key; a real key goes to .env or the panel"));

        return findings;
    }

    public static bool IsPortInUse(int port)
    {
        return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e => e.Port == port);
    }

    private static bool HasSdk10()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("dotnet", "--list-sdks") { RedirectStandardOutput = true })!;
            var sdks = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return sdks.Split('\n').Any(l => l.TrimStart().StartsWith("10.", StringComparison.Ordinal));
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
