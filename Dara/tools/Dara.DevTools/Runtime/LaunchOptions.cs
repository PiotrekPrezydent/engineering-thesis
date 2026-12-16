using Dara.DevTools.Runtime.State;

namespace Dara.DevTools.Runtime;

// the options of a start (up, restart, the menu)
public sealed record LaunchOptions
{
    public static LaunchOptions Default { get; } = new();

    // the migrations drop the databases first
    public bool Reset { get; init; }

    // the seed data of Dara.MigrationService (--seed <name>), only on empty databases; null: the migrations only
    public string? Seed { get; init; }

    // the api under dotnet watch; false: dotnet run
    public bool Watch { get; init; } = true;

    // the services in windows of their own instead of log files
    public bool Window { get; init; }

    public TimeSpan ReadyTimeout { get; init; } = TimeSpan.FromSeconds(120);

    public StartedBy StartedBy { get; init; } = StartedBy.Command;
}
