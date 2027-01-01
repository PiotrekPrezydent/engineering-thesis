using System.Text.Json;
using Dara.Modules.Identity.Domain.Users.Rules;

namespace Dara.MigrationService.Seeding;

// the configuration of the default seed, read before anything is written. The secrets come from the .env files,
// appsettings.json keeps them as empty strings; the key of the default server is the key of Dara.Storage.Api
// (Storage__ApiKeys__0 of Dara/src/.env). A problem names the variable, never its value
public sealed record DefaultSeedSettings(ServerAdminSettings? ServerAdmin, string? StorageUrl, string StorageAuthConfig)
{
    // null with the problems when something is missing; a database that has accounts needs no settings of ServerAdmin
    public static DefaultSeedSettings? Read(IConfiguration configuration, bool hasAccounts, out IReadOnlyList<string> problems)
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

        var serverAdmin = hasAccounts
            ? null
            : new ServerAdminSettings(Require("ServerAdminLogin"), Require("ServerAdminEmail"), Require("ServerAdminPassword"));
        var url = configuration["Storage:DefaultServer:Url"];
        var apiKey = Require("Storage:ApiKeys:0");

        if (serverAdmin is { Password.Length: > 0 } && new PasswordMustMeetPolicyRule(serverAdmin.Password).IsBroken())
            found.Add($"ServerAdminPassword needs {PasswordMustMeetPolicyRule.MinLength} to {PasswordMustMeetPolicyRule.MaxLength} characters");

        if (found.Count > 0)
            return null;

        // read by the handler of dara-storage in Plugins: {"apiKey":"..."}
        return new DefaultSeedSettings(serverAdmin, string.IsNullOrWhiteSpace(url) ? null : url, JsonSerializer.Serialize(new { apiKey }));
    }
}

public sealed record ServerAdminSettings(string Login, string Email, string Password);
