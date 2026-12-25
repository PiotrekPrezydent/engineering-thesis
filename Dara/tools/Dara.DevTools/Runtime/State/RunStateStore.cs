using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dara.DevTools.Runtime.State;

// Dara/.data/devtools/state.json. Several calls of the tool may run at once, so every change holds the lock file next to
// it, reads the file again, changes what it read and writes it whole through a temporary file. A file it cannot read is
// an error and stays as it is: an empty state in its place would lose the parts that run. Which entries are still alive
// decides ProcessSupervisor (PartProcess.Adopt)
public sealed class RunStateStore
{
    // another call holds the lock only for one read and write, an editor or a virus scanner the file for a moment
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(50);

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

    // the state after the change; nothing is written when the change gives back the state it got
    public RunState Update(Func<RunState, RunState> change)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        using var held = Patiently("another call of the tool holds the lock of its state",
            () => new FileStream(_file + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        var state = Load();
        var changed = change(state);
        if (!ReferenceEquals(changed, state))
            Save(changed);

        return changed;
    }

    private RunState Load()
    {
        if (!File.Exists(_file))
            return RunState.Empty;

        var text = Patiently($"{_file} cannot be read", () => File.ReadAllText(_file));
        try
        {
            var state = JsonSerializer.Deserialize<RunState>(text, Json);
            if (state?.Parts is not null)
                return state;
        }
        catch (JsonException)
        {
        }

        throw new InvalidOperationException($"{_file} is damaged and stays as it is; repair it, or stop the parts by hand and delete it");
    }

    private void Save(RunState state)
    {
        var temporary = _file + ".tmp";
        Patiently($"{_file} cannot be written", () =>
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(state, Json));
            File.Move(temporary, _file, overwrite: true);
            return true;
        });
    }

    private static T Patiently<T>(string problem, Func<T> action)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return action();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (watch.Elapsed >= Patience)
                    throw new InvalidOperationException($"{problem}: {e.Message}", e);

                Thread.Sleep(Pause);
            }
        }
    }
}
