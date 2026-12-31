using Dara.DevTools.Clients;
using Dara.DevTools.Environment;
using Dara.DevTools.Parts;
using Dara.DevTools.Parts.Clients;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Commands;

// client [--account a] [--name n] [--new] [--plugin p] [--isolated-console|--no-isolated-console]: a console client in a
// window of its own, each call its own instance dt-<name>; the client of that name signs in with a login code, --new
// registers a new one. The switches of the console of plugins go to Dara.Clients.Cli as they are. The menu asks for the
// account and the client
public sealed class ClientCommand : DevCommand
{
    public ClientCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "client";
    public override string Usage => "client [--account <a>] [--name <n>] [--new] [--plugin <p>] [--isolated-console|--no-isolated-console]";
    public override string Summary => "Start a console client of an account of the seed (own window)";
    public override IReadOnlyCollection<string> Switches =>
        ["--account", "--name", "--new", "--plugin", "--isolated-console", "--no-isolated-console"];

    public override async Task<int> RunAsync(CommandLine line)
    {
        if (line.Has("--isolated-console") && line.Has("--no-isolated-console"))
            throw new ArgumentException("--isolated-console or --no-isolated-console, not both");

        var api = Supervisor.Catalog.Get(PartCatalog.Api);
        if (!(await api.ProbeAsync(Context, Supervisor.Running(api.Name), CancellationToken.None)).IsReady())
        {
            Context.Say($"x the api does not answer at {api.Address(Context)}; start it first (up backend)");
            return Failed;
        }

        bool? isolated = line.Has("--isolated-console") ? true : line.Has("--no-isolated-console") ? false : null;
        var client = line.Interactive
            ? await ChooseAsync(api.Address(Context)!)
            : new CliClientPart(line.Value("--account") ?? SeedAccounts.All[0], line.Value("--name") ?? CliClientPart.DefaultName,
                line.Has("--new"), line.Value("--plugin"), isolated);
        if (client is null)
            return Done;

        if (Supervisor.Running(client.Name) is not null && client.ConflictWith(Supervisor.Entry(client.Name)?.Details) is { } other)
        {
            Context.Say($"x {client.Name} runs already as {other}; stop it first (down {client.Name}) or give another --name");
            return Failed;
        }

        return await Supervisor.StartAsync(client, OptionsOf(line, null)) ? Done : Failed;
    }

    // the account, then one of its clients or a new one
    private async Task<CliClientPart?> ChooseAsync(Uri server)
    {
        var prompt = Context.Prompt;
        if (!prompt.TryChoose("Account", SeedAccounts.All, a => a, out var account))
            return null;

        if (SeedAccounts.Password(Context.Env) is not { } password)
        {
            Context.Say($"x no {SeedAccounts.PasswordKey} in {Context.Env.Migrations.Name}: {EnvironmentCheck.SetupFix}");
            return null;
        }

        IReadOnlyList<PanelApi.AccountClient> clients;
        using (var panel = new PanelApi(server))
            clients = await panel.SignInAsync(account, password) ? await panel.GetClientsAsync() : [];

        var choices = clients.Where(c => !c.IsRevoked).Select(c => (Name: (string?)c.Name, Label: $"{c.Name} ({c.Kind})"))
            .Append((Name: null, Label: "new client"))
            .ToList();
        if (!prompt.TryChoose($"Client of {account}", choices, c => c.Label, out var chosen))
            return null;

        var name = chosen.Name;
        if (name is null && !prompt.TryText("Name of the new client", $"{account}-{Supervisor.Entries.Count + 1}", out name))
            return null;

        return new CliClientPart(account, name, isNew: chosen.Name is null);
    }
}
