using Dara.DevTools.Clients;
using Dara.DevTools.Environment;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Parts.Clients;

// a console client of an account of the seed run from its build in artifacts/ in a window of its own, with an
// instance of its own (dt-<name>) and a fresh code of the panel on every start: a login code for the client of that
// name, a registration code (with --name) for a new one. A client of the tool is always temporary: after it ends, the
// folder of its instance goes away. The mode of the plugins (--isolated-console, --no-isolated-console) goes to the
// client only when it was given, else the client keeps its own default
public sealed class CliClientPart : IPart
{
    public const string DefaultName = "devtools";

    private const string AccountKey = "account";
    private const string NameKey = "name";
    private const string ConsoleKey = "console";
    private const string Isolated = "isolated";
    private const string InProcess = "in-process";

    public CliClientPart(string account, string clientName, bool isNew = false, string? plugin = null, bool? isolatedConsole = null)
    {
        Account = account;
        ClientName = clientName;
        IsNew = isNew;
        Plugin = plugin;
        IsolatedConsole = isolatedConsole;
        Instance = ClientInstance.InstanceName(clientName);
    }

    // the client of up all: the first account of the seed, a client named devtools
    public static CliClientPart Default => new(SeedAccounts.All[0], DefaultName);

    public string Account { get; }
    public string ClientName { get; }
    public bool IsNew { get; }
    public string? Plugin { get; }
    public bool? IsolatedConsole { get; }
    public string Instance { get; }

    public string Name => PartCatalog.ClientCli + PartCatalog.InstanceSeparator + Instance;
    public PartKind Kind => PartKind.Interactive;
    public IReadOnlyList<string> DependsOn => [PartCatalog.Api];

    public IReadOnlyList<EnvRequirement> RequiredEnv(LaunchOptions options)
    {
        return [new EnvRequirement(EnvFileId.Migrations, SeedAccounts.PasswordKey)];
    }

    // what state.json keeps to start it again (reload-clients): never a secret
    public Dictionary<string, string> Details()
    {
        var details = new Dictionary<string, string> { [AccountKey] = Account, [NameKey] = ClientName };
        if (IsolatedConsole is { } isolated)
            details[ConsoleKey] = isolated ? Isolated : InProcess;
        return details;
    }

    // the client of an entry of state.json, an existing client of the server by now
    public static CliClientPart FromDetails(string name, IReadOnlyDictionary<string, string>? details)
    {
        var clientName = details?.GetValueOrDefault(NameKey) ?? name[(name.IndexOf(PartCatalog.InstanceSeparator) + 1)..].Replace(ClientInstance.Prefix, "");
        var console = details?.GetValueOrDefault(ConsoleKey);
        return new CliClientPart(details?.GetValueOrDefault(AccountKey) ?? SeedAccounts.All[0], clientName,
            isolatedConsole: console is null ? null : console == Isolated);
    }

    // the client of the running window of this instance when it is another one than this: the name of the instance has
    // neither the account nor every character of the name, and a new client is never the one that runs
    public string? ConflictWith(IReadOnlyDictionary<string, string>? running)
    {
        var name = running?.GetValueOrDefault(NameKey);
        var account = running?.GetValueOrDefault(AccountKey);
        return !IsNew && name == ClientName && account == Account ? null : $"{name} of {account}";
    }

    public async Task<PartLaunch?> PrepareAsync(PartContext context)
    {
        var paths = context.Paths;
        if (!File.Exists(paths.ClientExe))
        {
            context.Say($"{Name}: the client is not built yet, building it");
            if (!await context.Shell.BuildAsync(paths.ClientProject))
                return null;
        }

        if (Plugin is not null && !await BuildPluginAsync(context, Plugin))
            return null;

        var password = SeedAccounts.Password(context.Env);
        if (password is null)
        {
            context.Say($"x {Name}: no {SeedAccounts.PasswordKey} in {context.Env.Migrations.Name}: {EnvironmentCheck.SetupFix}");
            return null;
        }

        var server = LaunchSettingsReader.HttpUrl(paths.ApiProject);
        var code = await CodeAsync(context, server, password);
        if (code is null)
            return null;

        List<string> arguments = ["--instance", Instance, "--server", server.ToString(), code.Value.Argument, code.Value.Code];
        if (code.Value.Argument == "--register-code")
            arguments.AddRange(["--name", ClientName]);
        if (IsolatedConsole is { } isolated)
            arguments.Add(isolated ? "--isolated-console" : "--no-isolated-console");

        return new PartLaunch(paths.ClientExe, arguments, Path.GetDirectoryName(paths.ClientExe)!, LaunchMode.Window);
    }

    public Task<HealthState> ProbeAsync(PartContext context, PartProcess? process, CancellationToken cancellationToken)
    {
        return Task.FromResult(HealthStates.OfProcess(process));
    }

    public void CleanUp(PartContext context)
    {
        var (removed, attempts, took) = ClientInstance.RemoveFolder(Instance);
        if (attempts > 0)
            context.Say($"{Name}: {(removed ? "removed" : "could not remove")} {ClientInstance.DataFolder(Instance)} after {attempts} attempts ({took.TotalMilliseconds:0} ms)");
    }

    // the plugin of Dara/plugins by its folder name, with or without Dara.Plugins.
    private static async Task<bool> BuildPluginAsync(PartContext context, string plugin)
    {
        var project = new[] { plugin, "Dara.Plugins." + plugin }
            .Select(n => Path.Combine(context.Paths.PluginSources, n))
            .FirstOrDefault(Directory.Exists);
        if (project is null)
        {
            context.Say($"x no plugin {plugin} in {context.Paths.Show(context.Paths.PluginSources)}");
            return false;
        }

        context.Say($"building the plugin {Path.GetFileName(project)}");
        return await context.Shell.BuildAsync(project);
    }

    private async Task<(string Argument, string Code)?> CodeAsync(PartContext context, Uri server, string password)
    {
        using var panel = new PanelApi(server);
        try
        {
            if (!await panel.SignInAsync(Account, password))
            {
                context.Say($"x the account {Account} was refused; the databases may have other seed data (up backend --reset)");
                return null;
            }

            var clients = await panel.GetClientsAsync();
            var known = IsNew ? null : clients.FirstOrDefault(c => !c.IsRevoked && c.Name == ClientName);
            if (known is not null)
                return ("--login-code", await panel.LoginCodeAsync(known.ClientId));

            context.Say($"{Name}: registering a new client {ClientName} of {Account}");
            return ("--register-code", await panel.RegistrationCodeAsync());
        }
        catch (HttpRequestException)
        {
            context.Say($"x the api does not answer at {server}; start it first (up backend)");
            return null;
        }
        catch (InvalidOperationException e)
        {
            context.Say($"x {e.Message}");
            return null;
        }
    }
}
