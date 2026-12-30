using System.ComponentModel.DataAnnotations;

namespace Dara.Plugins.Music.Functions;

// sample plugin: the music player of the device, simulated in the memory of the plugin process. The name of the player and
// the highest volume are hidden parameters fixed by the installation; a new instance serves each call, so the state is static.
// A text result says that it is a simulation, for the other results the documentation of the method does
public class Music
{
    private static readonly Lock Gate = new();
    private static PlayerState _state = PlayerState.Initial;

    public async Task<string> Play(
        [StringLength(200, MinimumLength = 1)] string query,
        bool shuffle = false,
        string playerName = "speaker",
        int maxVolume = 100,
        [Range(0, 100)] int startVolume = 30,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxVolume);
        await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
        var state = Change(current => new PlayerState(query, shuffle, false, 1, Math.Min(current.Volume ?? startVolume, maxVolume)));
        return $"{playerName}: {Describe(state)}";
    }

    public void Pause()
    {
        Change(current => current with { Paused = true }, needsMusic: true);
    }

    public int Skip([Range(1, 20)] int tracks = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tracks, 1);
        Change(current => current with { Track = current.Track + tracks, Paused = false }, needsMusic: true);
        return tracks;
    }

    public int SetVolume([Range(0, 100)] int percent, int maxVolume = 100)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxVolume);
        return Change(current => current with { Volume = Math.Clamp(percent, 0, maxVolume) }).Volume!.Value;
    }

    public string NowPlaying(string playerName = "speaker", [Range(0, 100)] int startVolume = 30)
    {
        PlayerState state;
        lock (Gate)
        {
            state = _state;
        }

        return $"{playerName}: {Describe(state with { Volume = state.Volume ?? startVolume })}";
    }

    // pausing and skipping need something playing
    private static PlayerState Change(Func<PlayerState, PlayerState> change, bool needsMusic = false)
    {
        lock (Gate)
        {
            if (needsMusic && _state.Query is null)
                throw new InvalidOperationException("nothing is playing, play something first");

            _state = change(_state);
            Console.WriteLine(Describe(_state));
            return _state;
        }
    }

    private static string Describe(PlayerState state)
    {
        var volume = state.Volume is { } percent ? $"volume {percent} %" : "volume not set";
        if (state.Query is null)
            return $"nothing is playing, {volume} (simulated)";

        var shuffled = state.Shuffle ? " shuffled" : "";
        return $"{(state.Paused ? "paused" : "playing")} {state.Query}{shuffled}, track {state.Track}, {volume} (simulated)";
    }

    private sealed record PlayerState(string? Query, bool Shuffle, bool Paused, int Track, int? Volume)
    {
        public static readonly PlayerState Initial = new(null, false, false, 0, null);
    }
}
