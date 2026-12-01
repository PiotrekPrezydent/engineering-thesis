using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Clients.Plugins.Lights;

// sample plugin: lights of a flat
public class Lights
{
    [Description("Turns the light in a room on or off")]
    public bool Switch(
        [Description("Room of the light")] [AllowedValues("kitchen", "living room", "bedroom", "hall")] string room,
        [Description("True turns the light on, false turns it off")] bool on)
    {
        ConsoleWindow.Show($"{nameof(Lights)}.{nameof(Switch)}", (nameof(room), room), (nameof(on), on));
        return on;
    }

    [Description("Sets the brightness of the light in a room")]
    public int SetBrightness(
        [Description("Room of the light")] [AllowedValues("kitchen", "living room", "bedroom", "hall")] string room,
        [Description("Brightness in percent")] [Range(1, 100)] int percent)
    {
        ConsoleWindow.Show($"{nameof(Lights)}.{nameof(SetBrightness)}", (nameof(room), room), (nameof(percent), percent));
        return percent;
    }

    [Description("Sets the color of the light in a room")]
    public LightColor SetColor(
        [Description("Room of the light")] [AllowedValues("kitchen", "living room", "bedroom", "hall")] string room,
        [Description("Color of the light")] LightColor color = LightColor.Warm)
    {
        ConsoleWindow.Show($"{nameof(Lights)}.{nameof(SetColor)}", (nameof(room), room), (nameof(color), color));
        return color;
    }
}
