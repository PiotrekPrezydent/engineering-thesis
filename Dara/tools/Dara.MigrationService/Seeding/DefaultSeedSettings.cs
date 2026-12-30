using System.Text.Json;

namespace Dara.MigrationService.Seeding;

// the configuration of the default seed, read before anything is written. The secrets come from the .env files,
// appsettings.json keeps them as empty strings; the key of the default server is the key of Dara.Storage.Api
// (Storage__ApiKeys__0 of Dara/src/.env). A problem names the variable, never its value
public sealed record DefaultSeedSettings(
    string ServerAdminLogin,
    string ServerAdminEmail,
    string ServerAdminPassword,
    string StorageUrl,
    string StorageAuthConfig)
{
    // the policy of passwords in Identity (PasswordMustMeetPolicyRule)
    private const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 128;

    // null with the problems when something is missing
    public static DefaultSeedSettings? Read(IConfiguration configuration, out IReadOnlyList<string> problems)
    {
        var found = new List<string>();
        problems = found;

        string Require(string key)
        {
            var value = configuration[key];
            if (string.IsNullOrWhiteSpace(value))
                found.Add($"No {key.Replace(":", "__")}");
            return value ?? "";
        }

        var login = Require("ServerAdminLogin");
        var email = Require("ServerAdminEmail");
        var password = Require("ServerAdminPassword");
        var url = Require("Storage:DefaultServer:Url");
        var apiKey = Require("Storage:ApiKeys:0");

        if (password.Length > 0 && password.Length is < MinPasswordLength or > MaxPasswordLength)
            found.Add($"ServerAdminPassword needs {MinPasswordLength} to {MaxPasswordLength} characters");

        if (found.Count > 0)
            return null;

        // read by the handler of dara-storage in Plugins: {"apiKey":"..."}
        return new DefaultSeedSettings(login, email, password, url, JsonSerializer.Serialize(new { apiKey }));
    }
}
