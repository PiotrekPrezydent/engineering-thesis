using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Dara.Plugins.RoomComputer;

// sample plugin: the computer of a lecture room with its projector
public class RoomComputer
{
    [Description("Opens a presentation on the projector")]
    public string OpenPresentation(
        [Description("Address of the presentation")] Uri address,
        [Description("Slide shown first")] [Range(1, 500)] int slide = 1)
    {
        return $"opened {address} at slide {slide}";
    }

    [Description("Turns the projector on or off")]
    public bool SwitchProjector([Description("True turns the projector on, false turns it off")] bool on)
    {
        return on;
    }

    [Description("Locks the screen of the computer")]
    public void LockScreen()
    {
    }

    [Description("Shuts the computer down at the given time")]
    public string ScheduleShutdown(
        [Description("Time of the shutdown")] TimeOnly at,
        [Description("Message shown to the people in the room")] [StringLength(200)] string? message = null)
    {
        return $"shutdown at {at:HH:mm}";
    }
}
