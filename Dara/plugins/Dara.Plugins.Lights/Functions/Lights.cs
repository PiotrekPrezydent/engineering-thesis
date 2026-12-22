using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using Dara.Plugins.Lights.Values;

namespace Dara.Plugins.Lights.Functions;

// sample plugin: lights of a flat, simulated in the memory of the plugin process. The rooms and the highest brightness
// are hidden parameters fixed by the installation; a new instance serves each call, so the state is static. A text result
// says that it is a simulation, for the other results the documentation of the method does
public class Lights
{
    private const string DefaultRooms = "kitchen,living room,bedroom,hall";

    private static readonly ConcurrentDictionary<string, LightState> States = new(StringComparer.OrdinalIgnoreCase);

    public bool Switch(
        [StringLength(50)] string room,
        bool on,
        string rooms = DefaultRooms,
        int maxBrightness = 100,
        LightColor defaultColor = LightColor.Warm)
    {
        CheckMaxBrightness(maxBrightness);
        Update(FindRoom(room, rooms), current => current with
        {
            On = on,
            Brightness = Math.Min(current.Brightness, maxBrightness),
            Color = on ? current.Color ?? defaultColor : current.Color
        });
        return on;
    }

    public int SetBrightness(
        [StringLength(50)] string room,
        [Range(1, 100)] int percent,
        string rooms = DefaultRooms,
        int maxBrightness = 100)
    {
        CheckMaxBrightness(maxBrightness);
        var state = Update(FindRoom(room, rooms), current => current with { Brightness = Math.Clamp(percent, 1, maxBrightness) });
        return state.Brightness;
    }

    public LightColor SetColor(
        [StringLength(50)] string room,
        LightColor color = LightColor.Warm,
        string rooms = DefaultRooms)
    {
        Update(FindRoom(room, rooms), current => current with { Color = color });
        return color;
    }

    public string GetLights(string rooms = DefaultRooms)
    {
        var lines = RoomList(rooms).Select(room => Describe(room, States.GetValueOrDefault(room, LightState.Initial))).ToList();
        return lines.Count == 0 ? "this device has no lights" : string.Join("\n", lines);
    }

    private static LightState Update(string room, Func<LightState, LightState> change)
    {
        var state = States.AddOrUpdate(room, _ => change(LightState.Initial), (_, current) => change(current));
        Console.WriteLine(Describe(room, state));
        return state;
    }

    private static string FindRoom(string room, string rooms)
    {
        var list = RoomList(rooms);
        return list.FirstOrDefault(r => string.Equals(r, room.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"{room} is not a room of this device; the rooms are: {string.Join(", ", list)}", nameof(room));
    }

    // the rooms of the installation, trimmed and without empty ones; a room listed twice is a broken installation
    private static List<string> RoomList(string rooms)
    {
        var list = new List<string>();
        foreach (var room in rooms.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (list.Contains(room, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException($"the room {room} is listed twice in the rooms of this device");

            list.Add(room);
        }

        return list;
    }

    private static void CheckMaxBrightness(int maxBrightness)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxBrightness, 1);
    }

    private static string Describe(string room, LightState state)
    {
        return $"{room}: {(state.On ? "on" : "off")}, brightness {state.Brightness} %, color {state.Color?.ToString() ?? "not set"} (simulated)";
    }

    private sealed record LightState(bool On, int Brightness, LightColor? Color)
    {
        public static readonly LightState Initial = new(false, 100, null);
    }
}
