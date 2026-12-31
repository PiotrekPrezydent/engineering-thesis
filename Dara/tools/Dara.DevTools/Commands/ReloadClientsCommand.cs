using Dara.DevTools.Parts;
using Dara.DevTools.Parts.Clients;

namespace Dara.DevTools.Commands;

// reload-clients: a running client locks the files of its build, so every console client stops before the build of
// Dara.Clients.Cli and starts again after it, signed in as the client it was
public sealed class ReloadClientsCommand : DevCommand
{
    public ReloadClientsCommand(PartContext context) : base(context)
    {
    }

    public override string Name => "reload-clients";
    public override string Usage => "reload-clients";
    public override string Summary => "Rebuild the console client and restart every client";

    public override async Task<int> RunAsync(CommandLine line)
    {
        var clients = Supervisor.Entries
            .Where(e => e.Kind == PartKind.Interactive && Supervisor.Running(e.Part) is not null)
            .Select(e => (Part: CliClientPart.FromDetails(e.Part, e.Details), Options: e.Again(OptionsOf(line, null))))
            .ToList();
        foreach (var client in clients)
        {
            if (await Supervisor.StopAsync(client.Part.Name))
                continue;

            Context.Say("x no build while a client runs, the stopped clients stay stopped");
            return Failed;
        }

        if (!await Context.Shell.BuildAsync(Context.Paths.ClientProject))
        {
            Context.Say("x the build of the client failed, the clients stay stopped");
            return Failed;
        }

        var started = 0;
        foreach (var client in clients)
            started += await Supervisor.StartAsync(client.Part, client.Options) ? 1 : 0;

        Context.Say($"restarted {started} of {clients.Count} clients");
        return started == clients.Count ? Done : Failed;
    }
}
