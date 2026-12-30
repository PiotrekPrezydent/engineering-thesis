namespace Dara.Measurements.Series;

public sealed class SeriesState
{
    public Dictionary<string, FileState> Files { get; set; } = [];
    public List<Session> Sessions { get; set; } = [];

    // the unit whose rows are not saved yet
    public InterruptedUnit? Running { get; set; }

    // units that a stop of the program broke; each was repeated from its beginning, the thesis has to mention them
    public List<InterruptedUnit> Interrupted { get; set; } = [];

    // null in a series made before the program noted them
    public List<Pause>? Pauses { get; set; }

    public List<string> Done { get; set; } = [];
}

// Command has the options of the start, also those that do not shape a result, like the pause between prompts
public sealed record Session(DateTime StartedAt, string Command, MachineInfo Machine);

public sealed record InterruptedUnit(string Unit, DateTime StartedAt);

// a time when the computer slept, Unit: what was running then
public sealed record Pause(DateTime From, double Seconds, string? Unit);
