namespace Dara.DevTools.Runtime.State;

// the state of every call of the tool: the parts it started and the seed data the databases got last
public sealed record RunState(string? Seed, IReadOnlyList<RunStateEntry> Parts)
{
    public static RunState Empty { get; } = new(null, []);
}
