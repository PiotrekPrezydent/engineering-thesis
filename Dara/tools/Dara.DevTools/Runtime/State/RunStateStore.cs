using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dara.DevTools.Runtime.State;

// the state of every call of the tool: the parts it started and the seed data the databases got last
public sealed record RunState(string? Seed, List<RunStateEntry> Parts)
{
    public static RunState Empty => new(null, []);
}

// Dara/.data/devtools/state.json, written whole through a temporary file, so a reader never sees half of it; a file
// it cannot read counts as empty. Which entries are still alive decides ProcessSupervisor (PartProcess.Adopt)
public sealed class RunStateStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _file;

    public RunStateStore(string file)
    {
        _file = file;
    }

    public RunState Load()
    {
        if (!File.Exists(_file))
            return RunState.Empty;

        try
        {
            var state = JsonSerializer.Deserialize<RunState>(File.ReadAllText(_file), Json);
            return state is null ? RunState.Empty : state with { Parts = state.Parts ?? [] };
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            return RunState.Empty;
        }
    }

    public void Save(RunState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var temporary = _file + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(state, Json));
        File.Move(temporary, _file, overwrite: true);
    }
}
