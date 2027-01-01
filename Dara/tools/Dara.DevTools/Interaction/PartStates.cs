using Dara.DevTools.Environment;
using Dara.DevTools.Parts;
using Dara.DevTools.Parts.SqlServer;
using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.Interaction;

// the names and states of the parts as the menu shows them. Only processes and open ports are looked at, so every drawing
// of the menu can ask; status asks the parts themselves (/health, docker)
public sealed class PartStates
{
    private readonly PartContext _context;
    private readonly Func<int, bool> _isPortInUse;

    public PartStates(PartContext context, Func<int, bool>? isPortInUse = null)
    {
        _context = context;
        _isPortInUse = isPortInUse ?? ToolProbe.IsPortInUse;
    }

    public static string NameOf(string part)
    {
        return part switch
        {
            PartCatalog.SqlServer => "SQL Server",
            PartCatalog.Migrations => "Migrations",
            PartCatalog.StorageApi => "File storage",
            PartCatalog.WebPanel => "Web panel",
            PartCatalog.Api => "API server",
            PartCatalog.AgentTests => "AI tests",
            _ when part.StartsWith(PartCatalog.ClientCli + PartCatalog.InstanceSeparator, StringComparison.OrdinalIgnoreCase)
                => "Client " + part[(PartCatalog.ClientCli.Length + 1)..].Replace(Clients.ClientInstance.Prefix, ""),
            _ => part
        };
    }

    // the line above the menu: the database, the servers (also the ones another tool started) and the clients
    public IReadOnlyList<(string Name, PartState State)> Overview()
    {
        var supervisor = _context.Supervisor;
        var clients = supervisor.Entries.Count(e => e.Kind == PartKind.Interactive && IsRunning(e));
        return
        [
            .. supervisor.Catalog.All.Where(p => p.Kind is PartKind.Container or PartKind.Service)
                .Select(p => (NameOf(p.Name), Of(p.Name, p.Kind, supervisor.Entry(p.Name)))),
            (clients == 1 ? "1 client" : $"{clients} clients", clients == 0 ? PartState.Stopped : PartState.Running)
        ];
    }

    public PartState Of(RunStateEntry entry)
    {
        return Of(entry.Part, entry.Kind, entry);
    }

    private PartState Of(string name, PartKind kind, RunStateEntry? entry)
    {
        var runs = entry is not null && IsRunning(entry);
        // a closed window of a client has an exit code too, but nothing went wrong
        var ended = entry?.ExitCode is null or 0 || kind == PartKind.Interactive ? PartState.Stopped : PartState.Failed;
        return kind switch
        {
            PartKind.Job => runs ? PartState.Running : entry?.ExitCode is 0 ? PartState.Done : ended,
            PartKind.Interactive => runs ? PartState.Running : ended,
            _ when PortOf(name) is { } port => _isPortInUse(port) ? PartState.Running : runs ? PartState.Starting : ended,
            _ => runs ? PartState.Running : ended
        };
    }

    // the end is in the state before the process counts as ended
    private bool IsRunning(RunStateEntry entry)
    {
        return entry.EndedAtUtc is null && _context.Supervisor.Running(entry.Part) is not null;
    }

    private int? PortOf(string name)
    {
        if (name == PartCatalog.SqlServer)
            return SqlServerPart.Port;

        try
        {
            return _context.Supervisor.Catalog.Find(name)?.Address(_context)?.Port;
        }
        catch (InvalidOperationException)
        {
            // the project has no address, its process is the sign
            return null;
        }
    }
}
