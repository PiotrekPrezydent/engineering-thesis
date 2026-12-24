using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.MigrationService.Seeding;

// --seed dev: five accounts with one password, a computer of alice that runs plugins, her agent configurations and her
// group "Dom" with bob and that computer. No plugins and installations: Dara.Api scans the default server in the
// background and adds the plugins of the build to ServerAdmin. The agent is Gemini with Seed__Providers__Gemini__ApiKey, else the dev provider,
// which answers without a model and a key
public sealed class DevSeeder : ISeeder
{
    private const string PasswordKey = "Seed:Accounts:Password";
    private const string GeminiKey = "Seed:Providers:Gemini:ApiKey";
    private const string ProtectionKey = "Modules:Groups:ApiKeyProtection:Key";
    private const string GeminiModel = "gemini-2.5-flash";

    // the policy of passwords in Identity (PasswordMustMeetPolicyRule)
    private const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 128;

    private string _password = "";
    private string? _geminiKey;

    private User _bob = null!;
    private User _alice = null!;
    private Client _kitchenPc = null!;
    private AgentConfiguration _homeAgent = null!;

    public string Name => "dev";

    public IReadOnlyList<string> ReadSettings(IConfiguration configuration, ILogger logger)
    {
        var problems = new List<string>();

        _password = configuration[PasswordKey] ?? "";
        if (_password.Length is < MinPasswordLength or > MaxPasswordLength)
            problems.Add($"{Variable(PasswordKey)} needs {MinPasswordLength} to {MaxPasswordLength} characters");

        _geminiKey = configuration[GeminiKey] is { Length: > 0 } key ? key : null;
        if (_geminiKey is null)
            logger.LogWarning("No {Variable}: the group Dom gets the dev provider", Variable(GeminiKey));
        else if (string.IsNullOrWhiteSpace(configuration[ProtectionKey]))
            problems.Add($"No {Variable(ProtectionKey)}: it encrypts {Variable(GeminiKey)}");

        return problems;
    }

    public void SeedUsers(SeedDatabase database)
    {
        _bob = Account(database, "bob");
        Account(database, "room-101");
        _alice = Account(database, "alice");
        Account(database, "carol");
        Account(database, "dave");
    }

    public void SeedClients(SeedDatabase database)
    {
        _kitchenPc = database.SeedClient(_alice, ClientKind.PluginHost, ClientDeviceType.Pc, "Kitchen PC");
    }

    public void SeedAgents(SeedDatabase database)
    {
        _homeAgent = database.SeedAgentConfiguration(_alice, "Dev", DevChatClientProvider.Name, DevChatClientProvider.Name);
        if (_geminiKey is null)
            return;

        var key = database.SeedApiKey(_alice, "Gemini", GoogleChatClientProvider.Name, _geminiKey);
        _homeAgent = database.SeedAgentConfiguration(_alice, "Gemini", GoogleChatClientProvider.Name, GeminiModel, key);
    }

    public void SeedPlugins(SeedDatabase database)
    {
    }

    public void SeedGroups(SeedDatabase database)
    {
        var home = database.SeedGroup(database.MainClientOf(_alice), "Dom", _homeAgent);
        database.SeedGroupMember(home, database.MainClientOf(_bob));
        database.SeedGroupMember(home, _kitchenPc);
    }

    private User Account(SeedDatabase database, string login) => database.SeedUser(login, $"{login}@dara.local", _password);

    private static string Variable(string key) => key.Replace(":", "__");
}
