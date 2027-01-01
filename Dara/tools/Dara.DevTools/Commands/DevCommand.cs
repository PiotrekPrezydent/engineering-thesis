using Dara.DevTools.Interaction;
using Dara.DevTools.Parts;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.State;
using Dara.DevTools.Stacks;

namespace Dara.DevTools.Commands;

// what the commands share: the context of the parts and the reading of parts, stacks and options
public abstract class DevCommand : IDevCommand
{
    public const int Done = 0;
    public const int Failed = 1;
    public const int WrongUse = 2;

    // the switches of up and restart
    protected static readonly string[] StartSwitches = ["--reset", "--seed", "--no-watch", "--window", "--timeout"];

    protected DevCommand(PartContext context)
    {
        Context = context;
    }

    public abstract string Name { get; }
    public abstract string Usage { get; }
    public abstract string Summary { get; }
    public virtual IReadOnlyCollection<string> Switches => [];

    protected PartContext Context { get; }
    protected ProcessSupervisor Supervisor => Context.Supervisor;

    public abstract Task<int> RunAsync(CommandLine line);

    // stacks and parts in one list; the seed of the first stack with one. InvalidOperationException for an unknown name
    protected (IReadOnlyList<IPart> Parts, string? StackSeed) Resolve(IEnumerable<string> names)
    {
        var parts = new List<IPart>();
        string? seed = null;
        foreach (var name in names)
        {
            if (StackCatalog.Find(name) is { } stack)
            {
                parts.AddRange(stack.Parts.Select(Supervisor.Catalog.Get));
                seed ??= stack.DefaultSeed;
                continue;
            }

            if (Supervisor.Catalog.Find(name) is not { } part)
                throw UnknownName(name);
            parts.Add(part);
        }

        return (parts.DistinctBy(p => p.Name).ToList(), seed);
    }

    // the names of parts for down: a stack gives its parts, client-cli stays as it is and means every client.
    // InvalidOperationException for an unknown name
    protected IReadOnlyList<string> NamesOf(IEnumerable<string> names)
    {
        return names.SelectMany(name => StackCatalog.Find(name) is { } stack ? stack.Parts
            : Supervisor.Catalog.Find(name) is not null ? [name]
            : throw UnknownName(name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    // --seed none: no seed data, also for a stack with one
    protected static LaunchOptions OptionsOf(CommandLine line, string? stackSeed)
    {
        var seed = line.Value("--seed") ?? stackSeed;
        return new LaunchOptions
        {
            Reset = line.Has("--reset"),
            Seed = seed is "none" ? null : seed,
            Watch = !line.Has("--no-watch"),
            Window = line.Has("--window"),
            ReadyTimeout = TimeSpan.FromSeconds(line.Number("--timeout", 120)),
            StartedBy = line.Interactive ? StartedBy.Menu : StartedBy.Command
        };
    }

    private InvalidOperationException UnknownName(string name)
    {
        return new InvalidOperationException($"no part or stack {name}; stacks: {string.Join(", ", StackCatalog.All.Select(s => s.Name))}; " +
            $"parts: {string.Join(", ", Supervisor.Catalog.Names)}");
    }

    // a part of the state by its name, or chosen in the menu
    protected string? PartOf(CommandLine line, string title)
    {
        if (line.Positional.Count > 0)
            return line.Positional[0];

        if (!line.Interactive)
            return null;

        var names = Supervisor.Entries.Select(e => e.Part).ToList();
        if (names.Count == 0)
        {
            Context.Say("Nothing was started yet");
            return null;
        }

        return Context.Prompt.TryChoose(title, names, PartStates.NameOf, out var chosen) ? chosen : null;
    }
}
