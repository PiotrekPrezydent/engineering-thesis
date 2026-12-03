using Dara.DevTools.Clients;
using Dara.DevTools.Interaction;
using Dara.DevTools.Plugins;
using Dara.DevTools.Processes;
using Dara.DevTools.Server;

namespace Dara.DevTools;

// the commands of the main menu; each one is a few calls of Prompt, ProcessBoard and a target
public sealed class DevCommands
{
    private static readonly string[] SeedAccounts = ["bob", "room-101"];

    private readonly DevPaths _paths;
    private readonly Prompt _prompt;
    private readonly ProcessBoard _board;

    public DevCommands(DevPaths paths, Prompt prompt, ProcessBoard board)
    {
        _paths = paths;
        _prompt = prompt;
        _board = board;
    }

    public IReadOnlyList<MenuItem> Items =>
    [
        new("start-server", "Start the server (dotnet watch, new window)", StartServerAsync),
        new("start-client-cli", "Start a console client (new window)", StartClientAsync),
        new("processes", "Processes: state, restart, stop", ProcessesAsync),
        new("reload-clients", "Rebuild the console client and restart every client", ReloadClientsAsync),
        new("plugins", "Plugins: functions, call one", PluginsAsync)
    ];

    public async Task StartServerAsync()
    {
        await _board.StartAsync(new ServerTarget(_paths, _prompt));
    }

    public async Task StartClientAsync()
    {
        if (!_prompt.TryChoose("Account", SeedAccounts, a => a, out var account))
            return;

        var password = EnvFile.Read(_paths.EnvFile)?.GetValueOrDefault("Seed__UserPassword") ?? "";
        using var panel = new PanelApi(DevPaths.ServerUrl);
        IReadOnlyList<PanelApi.AccountClient> clients;
        try
        {
            clients = await panel.SignInAsync(account, password) ? await panel.GetClientsAsync() : [];
        }
        catch (HttpRequestException)
        {
            _prompt.Say($"the server does not answer at {DevPaths.ServerUrl}; start it first (start-server)");
            return;
        }

        // the clients of the account and a new one at the end
        var choices = clients.Where(c => !c.IsRevoked).Select(c => (Name: (string?)c.Name, Label: $"{c.Name} ({c.ClientType})"))
            .Append((Name: null, Label: "new client"))
            .ToList();
        if (!_prompt.TryChoose($"Client of {account}", choices, c => c.Label, out var chosen))
            return;

        var instance = chosen.Name;
        if (instance is null && !_prompt.TryText("Name of the new client instance", $"new-{_board.All.Count + 1}", out instance))
            return;

        await _board.StartAsync(new ClientTarget(_paths, _prompt, account, instance, chosen.Name));
    }

    public async Task ProcessesAsync()
    {
        var menu = new Menu("Processes", _prompt, () =>
        [
            .. _board.All.Select(p => new MenuItem(p.Name, p.Describe(), () => ProcessAsync(p))),
            new MenuItem("stop-all", "Stop every process", () => _board.StopAllAsync()),
            new MenuItem("clear", "Forget the exited processes", () =>
            {
                _board.ClearExited();
                return Task.CompletedTask;
            })
        ]);
        await menu.RunAsync();
    }

    // a running client locks the files of its build, so all of them stop before the build and start after it
    public async Task ReloadClientsAsync()
    {
        var clients = _board.Running.Where(p => p.Target is ClientTarget).ToList();
        await _board.StopAllAsync(p => p.Target is ClientTarget);
        if (!await ConsoleCommand.BuildAsync(_paths.ClientProject))
        {
            _prompt.Say("the build of the client failed, the clients stay stopped");
            return;
        }

        var started = 0;
        foreach (var client in clients)
            started += await client.StartAsync() ? 1 : 0;

        _prompt.Say($"restarted {started} of {clients.Count} clients");
    }

    public async Task PluginsAsync()
    {
        var builds = PluginCatalog.Find(_paths.PluginBuilds);
        if (builds.Count == 0)
            _prompt.Say("no plugin builds in artifacts/plugins; build the solution first");

        if (!_prompt.TryChoose("Plugin", builds, b => b.Name, out var build))
            return;

        var context = PluginCatalog.Load(build, out var assembly);
        try
        {
            var functions = PluginCatalog.FunctionsOf(assembly);
            var reader = new ArgumentReader(_prompt);
            while (_prompt.TryChoose($"Function of {build.Name}", functions, Describe, out var function))
            {
                var arguments = reader.Read(function.Method);
                if (arguments is null)
                    continue;

                var outcome = await FunctionCall.InvokeAsync(function, arguments);
                _prompt.Say(outcome.Succeeded ? $"{function.Name} returned {outcome.Text}" : $"{function.Name} failed: {outcome.Text}");
            }
        }
        finally
        {
            context.Unload();
        }
    }

    private async Task ProcessAsync(DevProcess process)
    {
        var actions = process.IsRunning ? new[] { "restart", "stop" } : ["start again"];
        if (!_prompt.TryChoose(process.Describe(), actions, a => a, out var action))
            return;

        if (action == "stop")
            await process.StopAsync();
        else
            await process.RestartAsync();
    }

    private static string Describe(PluginFunction function)
    {
        var parameters = string.Join(", ", function.Method.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"));
        var description = function.Method.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false)
            .Cast<System.ComponentModel.DescriptionAttribute>().FirstOrDefault()?.Description;
        return description is null ? $"{function.Name}({parameters})" : $"{function.Name}({parameters}) - {description}";
    }
}
