using System.Text.Json;
using Dara.Plugins.Calendar.Guards;

namespace Dara.Plugins.Calendar.Storage;

// one calendar as <calendarName>.json in the data folder: a list of events with their times in UTC. A change holds the
// lock file of the calendar, so two processes of the device never write at once, and goes through a temporary file, so a
// reader never sees half a calendar
internal sealed class CalendarFile
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private static readonly TimeSpan LockWait = TimeSpan.FromSeconds(5);

    private readonly string _path;
    private readonly string _shownName;

    public CalendarFile(string folder, string calendarName)
    {
        if (string.IsNullOrWhiteSpace(calendarName) || calendarName is "." or ".."
            || calendarName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException($"{calendarName} is not a calendar name this device can keep", nameof(calendarName));

        _path = Path.Combine(folder, calendarName + ".json");
        _shownName = $"the calendar {calendarName}";
        FileOperationException.Guard(_shownName, () => Directory.CreateDirectory(folder));
    }

    public IReadOnlyList<Entry> Read()
    {
        if (!File.Exists(_path))
            return [];

        return JsonSerializer.Deserialize<List<Entry>>(FileOperationException.Guard(_shownName, () => File.ReadAllText(_path)), Json) ?? [];
    }

    // the change gets the events and says whether it changed them; only a change is written
    public bool Change(Func<List<Entry>, bool> change)
    {
        using var held = FileOperationException.Guard(_shownName, Lock);
        var events = Read().ToList();
        if (!change(events))
            return false;

        var temporary = $"{_path}.{Guid.NewGuid():N}.tmp";
        FileOperationException.Guard(_shownName, () =>
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(events, Json));
            File.Move(temporary, _path, true);
        });
        return true;
    }

    private FileStream Lock()
    {
        var until = DateTime.UtcNow + LockWait;
        while (true)
        {
            try
            {
                return new FileStream(_path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < until)
            {
                Thread.Sleep(50);
            }
            catch (IOException)
            {
                throw new FileOperationException("the calendar is busy, try again");
            }
        }
    }

    public sealed record Entry(string Title, DateTimeOffset Start, DateTimeOffset End, string Place);
}
