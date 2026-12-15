using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Dara.Plugins.Lights;

// sample plugin: lights of a flat
public class Lights
{
    [Description("Turns the light in a room on or off")]
    public bool Switch(
        [Description("Room of the light")] [AllowedValues("kitchen", "living room", "bedroom", "hall")] string room,
        [Description("True turns the light on, false turns it off")] bool on)
    {
        return on;
    }

    [Description("Sets the brightness of the light in a room")]
    public int SetBrightness(
        [Description("Room of the light")] [AllowedValues("kitchen", "living room", "bedroom", "hall")] string room,
        [Description("Brightness in percent")] [Range(1, 100)] int percent)
    {
        return percent;
    }

    [Description("Sets the color of the light in a room")]
    public LightColor SetColor(
        [Description("Room of the light")] [AllowedValues("kitchen", "living room", "bedroom", "hall")] string room,
        [Description("Color of the light")] LightColor color = LightColor.Warm)
    {
        return color;
    }
}
