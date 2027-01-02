using System.Globalization;
using System.Text.RegularExpressions;
using Dara.Plugins.Sound.Commands;

namespace Dara.Plugins.Sound.Volume;

// the volume of the default output of the device: the audio interface of Windows, osascript of macOS and pactl of Linux;
// a change gives the state read after it
internal static partial class SystemVolume
{
    private const string MacState = "set s to get volume settings";
    private const string MacAnswer = "(output volume of s as text) & \"% \" & (output muted of s as text)";
    private const string LinuxOutput = "@DEFAULT_SINK@";

    public static async Task<VolumeState> ReadAsync(CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows())
            return WindowsVolume.Read();

        if (OperatingSystem.IsMacOS())
        {
            var state = await SystemCommand.RunAsync("osascript", ["-e", MacState, "-e", MacAnswer], cancellationToken);
            return new VolumeState(Percent(state), state.Contains("true", StringComparison.Ordinal));
        }

        var volume = await SystemCommand.RunAsync("pactl", ["get-sink-volume", LinuxOutput], cancellationToken);
        var mute = await SystemCommand.RunAsync("pactl", ["get-sink-mute", LinuxOutput], cancellationToken);
        return new VolumeState(Percent(volume), mute.Contains("yes", StringComparison.Ordinal));
    }

    public static async Task<VolumeState> SetPercentAsync(int percent, CancellationToken cancellationToken)
    {
        var text = percent.ToString(CultureInfo.InvariantCulture);
        if (OperatingSystem.IsWindows())
            WindowsVolume.SetPercent(percent);
        else if (OperatingSystem.IsMacOS())
            await SystemCommand.RunAsync("osascript", ["-e", $"set volume output volume {text}"], cancellationToken);
        else
            await SystemCommand.RunAsync("pactl", ["set-sink-volume", LinuxOutput, $"{text}%"], cancellationToken);

        return await ReadAsync(cancellationToken);
    }

    public static async Task<VolumeState> SetMutedAsync(bool muted, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows())
            WindowsVolume.SetMuted(muted);
        else if (OperatingSystem.IsMacOS())
            await SystemCommand.RunAsync("osascript", ["-e", $"set volume output muted {(muted ? "true" : "false")}"], cancellationToken);
        else
            await SystemCommand.RunAsync("pactl", ["set-sink-mute", LinuxOutput, muted ? "1" : "0"], cancellationToken);

        return await ReadAsync(cancellationToken);
    }

    // an output without its own volume, for example a monitor, gives no number
    private static int Percent(string answer)
    {
        var match = FirstPercent().Match(answer);
        return match.Success
            ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
            : throw new InvalidOperationException("the sound output of this device has no volume to control");
    }

    [GeneratedRegex(@"(\d{1,3})%")]
    private static partial Regex FirstPercent();
}
