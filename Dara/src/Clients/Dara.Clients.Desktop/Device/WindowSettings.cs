using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Dara.Clients.Desktop.Device;

// what the window remembers next to the files of the client: the server of this device, which the saved session does not
// name. A lost or broken file only means that the user types the address again
public sealed class WindowSettings(string dataFolder, ILogger logger)
{
    private sealed record Saved(Uri? ServerUrl);

    private readonly string _file = Path.Combine(dataFolder, "window.json");

    public Uri? ReadServer()
    {
        try
        {
            return File.Exists(_file) ? JsonSerializer.Deserialize<Saved>(File.ReadAllText(_file))?.ServerUrl : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            logger.LogWarning("The settings of the window could not be read: {Message}", e.Message);
            return null;
        }
    }

    // a whole file or the old one, never half of it
    public void SaveServer(Uri server)
    {
        Directory.CreateDirectory(dataFolder);
        var written = _file + ".new";
        File.WriteAllText(written, JsonSerializer.Serialize(new Saved(server)));
        File.Move(written, _file, overwrite: true);
    }
}
