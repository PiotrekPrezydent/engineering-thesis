using System.ComponentModel.DataAnnotations;
using Dara.Plugins.Sound.Playback;
using Dara.Plugins.Sound.Volume;

namespace Dara.Plugins.Sound.Functions;

// sample plugin: the sound of the device, the volume of its output and the player that runs on it. The highest volume is
// a hidden parameter fixed by the installation. A result tells the state read from the system after the change
public class Sound
{
    public async Task<string> GetVolume(CancellationToken cancellationToken = default)
    {
        return Show(Describe(await SystemVolume.ReadAsync(cancellationToken)));
    }

    public async Task<string> SetVolume([Range(0, 100)] int percent, int maxVolume = 100, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxVolume);
        var highest = Math.Min(maxVolume, 100);
        var state = await SystemVolume.SetPercentAsync(Math.Clamp(percent, 0, highest), cancellationToken);
        return Show(percent > highest ? $"{Describe(state)}, the most this device allows" : Describe(state));
    }

    public async Task<string> SetMute(bool muted, CancellationToken cancellationToken = default)
    {
        return Show(Describe(await SystemVolume.SetMutedAsync(muted, cancellationToken)));
    }

    public async Task<string> Play(CancellationToken cancellationToken = default)
    {
        return Show(await MediaSessions.PlayAsync(cancellationToken) ? "playing" : "already playing");
    }

    public async Task<string> Pause(CancellationToken cancellationToken = default)
    {
        return Show(await MediaSessions.PauseAllAsync(cancellationToken) ? "paused" : "nothing is playing");
    }

    public async Task<string> NextTrack(CancellationToken cancellationToken = default)
    {
        await MediaSessions.NextAsync(cancellationToken);
        return Show("the player went to the next track");
    }

    public async Task<string> PreviousTrack(CancellationToken cancellationToken = default)
    {
        await MediaSessions.PreviousAsync(cancellationToken);
        return Show("the player went to the previous track or to the start of this one");
    }

    private static string Describe(VolumeState state)
    {
        return $"volume {state.Percent} %{(state.Muted ? ", muted" : "")}";
    }

    private static string Show(string result)
    {
        Console.WriteLine(result);
        return result;
    }
}
