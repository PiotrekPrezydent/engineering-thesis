using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dara.Measurements.Common;

namespace Dara.Measurements.Series;

// the folder of one series: series.json says what the series is and never changes, state.json says how far it is, the
// csv files have the rows of the finished units only. A second start goes on with the units that are left, and only
// when everything that shapes a result is the same as at the first one
public sealed class SeriesFolder : IDisposable
{
    public const string DefinitionFile = "series.json";
    private const string StateFile = "state.json";
    private const string LockFile = "series.lock";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly FileStream _lock;
    private readonly Dictionary<string, SeriesFile> _files = new(StringComparer.Ordinal);
    private readonly SeriesState _state;
    private WakeKeeper? _wakeKeeper;

    private SeriesFolder(string path, FileStream @lock, SeriesDefinition definition, SeriesState state)
    {
        Path = path;
        _lock = @lock;
        Definition = definition;
        _state = state;
    }

    public string Path { get; }
    public SeriesDefinition Definition { get; }
    public IReadOnlyList<string> Remaining => Definition.Units.Except(_state.Done).ToList();
    public int DoneCount => _state.Done.Count;
    public IReadOnlyList<InterruptedUnit> Interrupted => _state.Interrupted;

    // seed: null takes the one of the series or, for a new series, a random one; order: the units in their random order;
    // headers: the csv files of the series
    public static SeriesFolder Open(string path, string mode, bool isTrial, JsonObject settings, int? seed,
        Func<int, IReadOnlyList<string>> order, IReadOnlyDictionary<string, string> headers)
    {
        path = System.IO.Path.GetFullPath(path);
        settings = JsonNode.Parse(settings.ToJsonString())!.AsObject();
        RefuseTrialAmongResults(path, isTrial);
        Directory.CreateDirectory(path);
        var @lock = TakeLock(path);
        try
        {
            var definitionPath = System.IO.Path.Combine(path, DefinitionFile);
            var isNew = !File.Exists(definitionPath);
            if (isNew && Directory.EnumerateFileSystemEntries(path).Any(e => System.IO.Path.GetFileName(e) != LockFile))
                throw new Refusal($"{path} has files but no {DefinitionFile}: give an empty folder to a new series");

            SeriesFolder folder;
            if (isNew)
            {
                var chosen = seed ?? Random.Shared.Next(1, int.MaxValue);
                var definition = new SeriesDefinition(Guid.NewGuid().ToString("N")[..8], mode, isTrial, DateTime.UtcNow, chosen, settings, order(chosen));
                folder = new SeriesFolder(path, @lock, definition, new SeriesState());
                foreach (var (name, header) in headers)
                    folder._files[name] = SeriesFile.Create(System.IO.Path.Combine(path, name), header + "\n");

                folder.SaveState();
                WriteAtomically(definitionPath, JsonSerializer.Serialize(definition, Json));
            }
            else
            {
                var definition = ReadDefinition(path);
                RefuseAnotherSeries(path, definition, mode, isTrial, settings, seed);
                folder = new SeriesFolder(path, @lock, definition, ReadState(path));
                foreach (var name in headers.Keys)
                    folder._files[name] = SeriesFile.Reopen(System.IO.Path.Combine(path, name), folder._state.Files[name]);
            }

            return folder;
        }
        catch
        {
            @lock.Dispose();
            throw;
        }
    }

    public static SeriesDefinition ReadDefinition(string path)
    {
        return Read<SeriesDefinition>(path, DefinitionFile);
    }

    public static SeriesState ReadState(string path)
    {
        return Read<SeriesState>(path, StateFile);
    }

    // a session is one start of the program; a unit that was running when the last one ended goes to the interrupted ones
    public void BeginSession(IReadOnlyList<string> command, TimeProvider clock)
    {
        if (_state.Running is { } unit)
            _state.Interrupted.Add(unit);

        _state.Running = null;
        _state.Pauses ??= [];
        _wakeKeeper = new WakeKeeper(clock);
        _state.Sessions.Add(new Session(clock.GetUtcNow().UtcDateTime, string.Join(' ', command), MachineInfo.Read()));
        SaveState();
    }

    public void Begin(string unit)
    {
        _state.Running = new InterruptedUnit(unit, DateTime.UtcNow);
        SaveState();
    }

    // a row about something that happened next to the units, it finishes none of them
    public void Add(string name, string row)
    {
        _files[name].Append(row);
        SaveState();
    }

    // the rows first, the state after them: a crash in between leaves rows that the next start cuts off
    public void Complete(string unit, IReadOnlyDictionary<string, string> rows)
    {
        foreach (var (name, text) in rows)
            _files[name].Append(text);

        NotePauses();
        _state.Done.Add(unit);
        _state.Running = null;
        SaveState();
    }

    public void Dispose()
    {
        _wakeKeeper?.Dispose();
        foreach (var file in _files.Values)
            file.Dispose();
        _lock.Dispose();
    }

    private void NotePauses()
    {
        foreach (var pause in _wakeKeeper?.TakePauses() ?? [])
            _state.Pauses!.Add(pause with { Unit = _state.Running?.Unit });
    }

    private void SaveState()
    {
        NotePauses();
        _state.Files = _files.ToDictionary(f => f.Key, f => f.Value.State);
        WriteAtomically(System.IO.Path.Combine(Path, StateFile), JsonSerializer.Serialize(_state, Json));
    }

    // the raw results of the thesis lie in thesis/data, a trial must not look like one of them
    private static void RefuseTrialAmongResults(string path, bool isTrial)
    {
        if (isTrial && path.Replace('\\', '/').Contains("/thesis/data", StringComparison.OrdinalIgnoreCase))
            throw new Refusal("a trial does not go to thesis/data, give another --out");
    }

    private static FileStream TakeLock(string path)
    {
        try
        {
            return new FileStream(System.IO.Path.Combine(path, LockFile), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1,
                FileOptions.DeleteOnClose);
        }
        catch (IOException)
        {
            throw new Refusal($"another run of the program works on {path}");
        }
    }

    private static void RefuseAnotherSeries(string path, SeriesDefinition saved, string mode, bool isTrial, JsonObject settings, int? seed)
    {
        var differences = new List<string>();
        Compare("mode", saved.Mode, mode);
        Compare("trial", saved.IsTrial, isTrial);
        if (seed is not null)
            Compare("seed", saved.Seed, seed);

        foreach (var name in saved.Settings.Select(s => s.Key).Union(settings.Select(s => s.Key)))
            if (!JsonNode.DeepEquals(saved.Settings[name], settings[name]))
                Add(name, saved.Settings[name]?.ToJsonString(Json), settings[name]?.ToJsonString(Json));

        if (differences.Count > 0)
            throw new Refusal($"{path} has a series with other settings, its results are not mixed with new ones:\n"
                + $"{string.Join("\n", differences)}\nstart with the settings of the series or give another --out");

        void Compare(string name, object was, object? now)
        {
            if (!was.Equals(now))
                Add(name, was, now);
        }

        void Add(string name, object? was, object? now) => differences.Add($"  {name}: {was ?? "none"} in the series, {now ?? "none"} now");
    }

    private static T Read<T>(string path, string name)
    {
        var file = System.IO.Path.Combine(path, name);
        if (!File.Exists(file))
            throw new Refusal($"{path} is not a folder of a series, it has no {name}");

        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(file), Json) ?? throw new JsonException("no value");
        }
        catch (JsonException e)
        {
            throw new Refusal($"{file} cannot be read: {e.Message}");
        }
    }

    private static void WriteAtomically(string path, string text)
    {
        var next = path + ".next";
        File.WriteAllText(next, text);

        // a virus scanner may hold the old file for a moment
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(next, path, overwrite: true);
                return;
            }
            catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < 20)
            {
                Thread.Sleep(50);
            }
        }
    }
}
