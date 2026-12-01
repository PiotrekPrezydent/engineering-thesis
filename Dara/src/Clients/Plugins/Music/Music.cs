using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Clients.Plugins.Music;

// sample plugin: the music player of the device
public class Music
{
    [Description("Plays music that matches the query")]
    public async Task<string> Play(
        [Description("Title, artist or album")] [StringLength(200, MinimumLength = 1)] string query,
        [Description("Whether the tracks are shuffled")] bool shuffle = false,
        CancellationToken cancellationToken = default)
    {
        ConsoleWindow.Show($"{nameof(Music)}.{nameof(Play)}", (nameof(query), query), (nameof(shuffle), shuffle));
        await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
        return $"playing {query}";
    }

    [Description("Pauses the music")]
    public void Pause()
    {
        ConsoleWindow.Show($"{nameof(Music)}.{nameof(Pause)}");
    }

    [Description("Skips tracks forward")]
    public int Skip([Description("How many tracks are skipped")] [Range(1, 20)] int tracks = 1)
    {
        ConsoleWindow.Show($"{nameof(Music)}.{nameof(Skip)}", (nameof(tracks), tracks));
        return tracks;
    }

    [Description("Sets the volume of the music")]
    public int SetVolume([Description("Volume in percent")] [Range(0, 100)] int percent)
    {
        ConsoleWindow.Show($"{nameof(Music)}.{nameof(SetVolume)}", (nameof(percent), percent));
        return percent;
    }
}
