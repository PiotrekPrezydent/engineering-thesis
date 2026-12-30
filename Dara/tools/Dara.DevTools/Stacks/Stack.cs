namespace Dara.DevTools.Stacks;

// a named set of parts; up takes it like the list of its parts, with its seed data unless --seed says otherwise
public sealed record Stack(string Name, IReadOnlyList<string> Parts, string Description, string? DefaultSeed = null);
