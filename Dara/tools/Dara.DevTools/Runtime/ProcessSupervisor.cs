using System.ComponentModel;
using Dara.DevTools.Environment;
using Dara.DevTools.Interaction;
using Dara.DevTools.Logs;
using Dara.DevTools.Parts;
using Dara.DevTools.Parts.Clients;
using Dara.DevTools.Runtime.Readiness;
using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.Runtime;

// the parts of every call of the tool: one running process per part, a start in the order of DependencyPlan with
// waiting for readiness, a stop in reverse order, and the state in state.json, so status, logs and down work from
// another call too. A line when a part started here ends
public sealed class ProcessSupervisor
{
    private const int TailLines = 15;
    private const int PortAttempts = 20;

    private readonly object _lock = new();
    private readonly Dictionary<string, PartProcess> _processes = new(StringComparer.OrdinalIgnoreCase);
    private readonly RunStateStore _store;
    private RunState _state = RunState.Empty;
    private PartContext _context = null!;

    public ProcessSupervisor(RunStateStore store, PartCatalog catalog)
    {
        _store = store;
        Catalog = catalog;
    }

    public PartCatalog Catalog { get; }

    // the menu prints a line when a part ends; a command ends before its parts
    public bool ReportExits { get; set; }

    public string? Seed => _state.Seed;

    public IReadOnlyList<RunStateEntry> Entries
    {
        get
        {
            lock (_lock)
                return _state.Parts;
        }
    }

    // reads state.json: a process still alive is adopted, the entry of an ended one goes away and its part cleans up
    // (the folder of a client); the results of jobs stay
    public void Attach(PartContext context)
    {
        _context = context;
        var ended = new List<RunStateEntry>();
        Update(state =>
        {
            ended.AddRange(state.Parts.Where(e => e.ProcessId is not null && e.Kind is PartKind.Service or PartKind.Interactive && !PartProcess.IsAlive(e)));
            return ended.Count == 0 ? state : state with { Parts = state.Parts.Where(e => !ended.Contains(e)).ToList() };
        });
        foreach (var entry in ended)
            CleanUp(entry);
    }

    // the parts other calls have started or stopped since the last read
    public void Refresh()
    {
        Update(state => state);
    }

    // for a menu, which goes on with what it knows
    public void TryRefresh()
    {
        Safely("state", Refresh);
    }

    public PartProcess? Running(string part)
    {
        lock (_lock)
            return _processes.TryGetValue(part, out var process) && process.IsRunning ? process : null;
    }

    public RunStateEntry? Entry(string part)
    {
        lock (_lock)
            return _state.Parts.FirstOrDefault(e => IsOf(e, part));
    }

    // the check of the environment for the parts in this order
    public IReadOnlyList<Finding> Check(IReadOnlyList<IPart> order, LaunchOptions options)
    {
        var required = order.SelectMany(p => p.RequiredEnv(options)).ToList();
        var ports = order
            .Where(p => p.Kind == PartKind.Service && Running(p.Name) is null)
            .Select(p => (p.Name, Address: SafeAddress(p)))
            .Where(p => p.Address is not null)
            .Select(p => (p.Name, p.Address!.Port));
        return EnvironmentCheck.Run(_context.Env, required, order.Any(p => p.Kind == PartKind.Container), ports);
    }

    // the chosen parts in the order of their dependencies, each ready before the next; false at the first problem (it
    // is printed), the parts started so far keep running
    public async Task<bool> UpAsync(IReadOnlyList<IPart> chosen, LaunchOptions options, bool withDependencies)
    {
        var order = DependencyPlan.Order(chosen, Catalog.Get, withDependencies);
        _context.Say($"plan: {string.Join(" -> ", order.Select(p => p.Name))}");
        var findings = Check(order, options);
        foreach (var finding in findings)
            _context.Say($"{(finding.Blocks ? "x" : "i")} {finding.Problem}: {finding.Fix}");
        if (findings.Any(f => f.Blocks))
            return false;

        var migrations = order.Any(DependencyPlan.IsMigrations);
        if (migrations && options.Seed is { } seed && !options.Reset && Seed is { } last && last != seed)
            _context.Say($"i the databases have the seed data {last}; {seed} goes only to empty databases: add --reset for it");

        var stopped = new List<(IPart Part, LaunchOptions Options)>();
        var tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ready = true;
        foreach (var part in order)
        {
            ready = !DependencyPlan.IsMigrations(part) || await StopDatabaseHoldersAsync(stopped, options);
            if (!ready)
                break;

            tried.Add(part.Name);
            // a reset that fails half way leaves no seed data behind
            if (DependencyPlan.IsMigrations(part) && options.Reset)
                SetSeed(null);

            ready = await StartAsync(part, options);
            if (!ready)
                break;

            // the seed goes only to empty databases: after a reset, or the first time the tool sees one
            if (DependencyPlan.IsMigrations(part) && (options.Reset || (Seed is null && options.Seed is not null)))
                SetSeed(options.Seed);
        }

        // what stopped for the migrations runs again, after a failed start too
        foreach (var holder in stopped.Where(h => !tried.Contains(h.Part.Name)))
            ready &= await StartAsync(holder.Part, holder.Options);

        return ready;
    }

    // one part, ready or ended with 0 before it returns; a running service or window stays as it is
    public async Task<bool> StartAsync(IPart part, LaunchOptions options)
    {
        Refresh();
        if (Running(part.Name) is { } running)
        {
            if (part.Kind is not (PartKind.Service or PartKind.Interactive))
            {
                _context.Say($"x {part.Name}: {running.Describe()}, started by another call; wait for its end");
                return false;
            }

            _context.Say($"{part.Name}: already {running.Describe()}");
            return true;
        }

        _context.Options = options;
        PartLaunch? launch;
        try
        {
            launch = await part.PrepareAsync(_context);
        }
        catch (InvalidOperationException e)
        {
            _context.Say($"x {part.Name}: {e.Message}");
            return false;
        }

        if (launch is null)
            return false;

        var address = SafeAddress(part)?.ToString();
        if (launch.IsNone)
        {
            Record(new RunStateEntry(part.Name, part.Kind, LaunchMode.Background, options.StartedBy, null, DateTime.UtcNow, null)
            { ExitCode = 0, EndedAtUtc = DateTime.UtcNow, Address = address, Watch = options.Watch, Details = DetailsOf(part) });
            _context.Say($"{part.Name}: ready");
            return true;
        }

        // a server that still holds the port would answer for the new one
        if (part.Kind == PartKind.Service && SafeAddress(part) is { } listen && !await PortFreeAsync(listen.Port))
        {
            _context.Say($"x {part.Name}: port {listen.Port} is in use by another program; stop it first");
            return false;
        }

        var mode = launch.Mode;
        string? logFile;
        PartProcess process;
        try
        {
            logFile = mode == LaunchMode.Background ? LogFiles.Prepare(_context.Paths, part.Name) : null;
            process = PartProcess.Start(part.Name, launch, logFile);
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or IOException or UnauthorizedAccessException)
        {
            _context.Say($"x {part.Name}: not started, {e.Message}");
            return false;
        }

        var entry = new RunStateEntry(part.Name, part.Kind, mode, options.StartedBy, process.ProcessId, process.StartedAtUtc,
            logFile)
        { Address = address, Watch = options.Watch, Details = DetailsOf(part) };
        Track(process, entry);
        try
        {
            Record(entry);
        }
        catch (InvalidOperationException e)
        {
            // without an entry no call could stop it
            process.Watch();
            await process.StopAsync();
            _context.Say($"x {part.Name}: stopped again, {e.Message}");
            return false;
        }

        process.Watch();
        _context.Say($"{part.Name}: started, pid {process.ProcessId}{(logFile is null ? ", own window" : $", log {_context.Paths.Show(logFile)}")}");

        switch (part.Kind)
        {
            case PartKind.Job or PartKind.Container or PartKind.Served:
                await process.Ended;
                if (process.ExitCode == 0)
                {
                    _context.Say($"{part.Name}: done");
                    return true;
                }

                Fail(part, $"ended with {process.ExitCode?.ToString() ?? "an unknown code"}", logFile);
                return false;

            case PartKind.Service:
                var state = await ReadinessWaiter.WaitAsync(part, _context, process, options.ReadyTimeout);
                if (state.IsReady())
                    return true;

                Fail(part, state == HealthState.Stopped ? $"ended with {process.ExitCode?.ToString() ?? "an unknown code"}" : "not ready in time", logFile);
                return false;

            default:
                return true;
        }
    }

    // stops a part and starts it alone, without its dependencies; the migrations run again (with their stop of the api)
    public async Task<bool> RestartAsync(IPart part, LaunchOptions options)
    {
        return await StopAsync(part.Name) && await UpAsync([part], options, withDependencies: false);
    }

    // the named parts (a name of a kind of part, client-cli, takes all of its instances) or everything in the state,
    // dependent parts first; false when one did not stop
    public async Task<bool> DownAsync(IReadOnlyCollection<string>? names)
    {
        var entries = Entries.Select(e => e.Part)
            .Where(p => names is null || names.Any(n => p.Equals(n, StringComparison.OrdinalIgnoreCase)
                || p.StartsWith(n + PartCatalog.InstanceSeparator, StringComparison.OrdinalIgnoreCase)));
        var stopped = true;
        foreach (var name in DependencyPlan.StopOrder(entries, Catalog.All, Catalog.Get))
            stopped &= await StopAsync(name);

        return stopped;
    }

    public async Task StopStartedByMenuAsync()
    {
        TryRefresh();
        var names = Entries.Where(e => e.StartedBy == StartedBy.Menu).Select(e => e.Part).ToList();
        foreach (var name in DependencyPlan.StopOrder(names, Catalog.All, Catalog.Get))
        {
            try
            {
                await StopAsync(name);
            }
            catch (InvalidOperationException e)
            {
                // the others still have to stop
                _context.Say($"x {name}: {e.Message}");
            }
        }
    }

    // stops a part, cleans it up and forgets its entry; false when its process did not end: the entry stays then
    public async Task<bool> StopAsync(string name)
    {
        var entry = Entry(name);
        var part = entry is null ? Catalog.Find(name) : Catalog.Find(entry.Part, entry.Details);
        var process = Running(name);
        if (part is not null && (process is not null || entry?.Kind == PartKind.Container))
        {
            _context.Say($"{name}: stopping");
            await part.StopAsync(_context, process);
            if (process is { IsRunning: true })
            {
                _context.Say($"x {name}: pid {process.ProcessId} did not end, end it by hand and try again");
                return false;
            }
        }

        // an entry with another process is a new start of another call
        Update(state => state with { Parts = state.Parts.Where(e => !IsOf(e, name) || e.ProcessId != entry?.ProcessId).ToList() });
        return true;
    }

    // forgets what has ended; a container runs on after the command that started it, and without its entry down leaves it
    public void ClearEnded()
    {
        Update(state => state with { Parts = state.Parts.Where(e => e.Kind == PartKind.Container || PartProcess.IsAlive(e)).ToList() });
    }

    // adds what it stopped to the list, with the options it had; false when one did not stop
    private async Task<bool> StopDatabaseHoldersAsync(List<(IPart, LaunchOptions)> stopped, LaunchOptions options)
    {
        var holders = Catalog.All.Where(p => p.HoldsDatabase && Running(p.Name) is not null).ToList();
        foreach (var holder in holders)
        {
            _context.Say($"{holder.Name}: stopping for the migrations (they need the databases without other connections)");
            var again = Entry(holder.Name)?.Again(options) ?? options;
            if (!await StopAsync(holder.Name))
                return false;

            stopped.Add((holder, again));
        }

        return true;
    }

    private void Track(PartProcess process, RunStateEntry entry)
    {
        lock (_lock)
            _processes[process.Name] = process;

        process.Exited += p => OnExited(p, entry);
    }

    // on a thread of the pool, where an exception would end the tool
    private void OnExited(PartProcess process, RunStateEntry entry)
    {
        Safely(process.Name, () => Update(state => state.Parts.FirstOrDefault(e => IsOf(e, process.Name) && e.ProcessId == process.ProcessId) is { } own
            ? state with { Parts = state.Parts.Select(e => ReferenceEquals(e, own) ? e with { ExitCode = process.ExitCode, EndedAtUtc = DateTime.UtcNow } : e).ToList() }
            : state));

        // the folder of a client that runs again already is in use
        if (Entry(process.Name) is not { } current || current.ProcessId == process.ProcessId || !PartProcess.IsAlive(current))
            CleanUp(entry);
        if (ReportExits && entry.Kind is PartKind.Service or PartKind.Interactive)
            _context.Say($"{PartStates.NameOf(process.Name)} ended{(process.ExitCode is null or 0 ? "" : $", exit code {process.ExitCode}")}");
    }

    private void Record(RunStateEntry entry)
    {
        Update(state =>
        {
            if (state.Parts.FirstOrDefault(e => IsOf(e, entry.Part)) is { } other && PartProcess.IsAlive(other))
                throw new InvalidOperationException($"another call started {entry.Part} in the meantime, pid {other.ProcessId}");

            return state with { Parts = [.. state.Parts.Where(e => !IsOf(e, entry.Part)), entry] };
        });
    }

    private void SetSeed(string? seed)
    {
        Update(state => state with { Seed = seed });
    }

    // the one way to read and change the state: the change gets the state of the file now, with the entries of other
    // calls; a process one of them started is adopted
    private void Update(Func<RunState, RunState> change)
    {
        var adopted = new List<PartProcess>();
        lock (_lock)
        {
            _state = _store.Update(change);
            foreach (var entry in _state.Parts.Where(e => e.ProcessId is not null && e.EndedAtUtc is null))
            {
                if (_processes.TryGetValue(entry.Part, out var known) && known.ProcessId == entry.ProcessId)
                    continue;

                if (PartProcess.Adopt(entry) is not { } process)
                    continue;

                Track(process, entry);
                adopted.Add(process);
            }
        }

        foreach (var process in adopted)
            process.Watch();
    }

    private void CleanUp(RunStateEntry entry)
    {
        Safely(entry.Part, () => Catalog.Find(entry.Part, entry.Details)?.CleanUp(_context));
    }

    private void Safely(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            _context.Say($"x {what}: {e.Message}");
        }
    }

    private static bool IsOf(RunStateEntry entry, string part)
    {
        return entry.Part.Equals(part, StringComparison.OrdinalIgnoreCase);
    }

    private void Fail(IPart part, string reason, string? logFile)
    {
        _context.Say($"x {part.Name}: {reason}");
        if (logFile is null || !File.Exists(logFile))
            return;

        _context.Say($"  last lines of {_context.Paths.Show(logFile)} (logs {part.Name} shows more):");
        using var stream = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        var lines = reader.ReadToEnd().Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).TakeLast(TailLines);
        foreach (var line in lines)
            _context.Say("  " + line);
    }

    // a port freed by a stop may stay taken for a moment
    private static async Task<bool> PortFreeAsync(int port)
    {
        for (var attempt = 0; attempt < PortAttempts; attempt++)
        {
            if (!ToolProbe.IsPortInUse(port))
                return true;

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        return false;
    }

    private Uri? SafeAddress(IPart part)
    {
        try
        {
            return part.Address(_context);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static Dictionary<string, string>? DetailsOf(IPart part)
    {
        return part is CliClientPart client ? client.Details() : null;
    }
}
