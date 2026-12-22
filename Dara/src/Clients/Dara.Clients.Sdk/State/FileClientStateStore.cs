using System.Text.Json;

namespace Dara.Clients.Sdk.State;

// state.json in the folder of the instance, written atomically: a temporary file next to it replaces the old one, so a
// crash leaves the old state or the new one, never half of a file. Outside Windows only the user of the app may read it
// (0600), on Windows the folder of the user profile does that; any code of this user, a plugin too, can still read it
public sealed class FileClientStateStore : IClientStateStore
{
    public const string FileName = "state.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _folder;

    public FileClientStateStore(string folder)
    {
        _folder = folder;
    }

    public string FilePath => Path.Combine(_folder, FileName);

    public async Task<ClientState?> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(FilePath))
            return null;

        try
        {
            await using var stream = File.OpenRead(FilePath);
            var state = await JsonSerializer.DeserializeAsync<ClientState>(stream, JsonOptions, cancellationToken);
            return state is { RefreshToken.Length: > 0 } && state.ClientId != Guid.Empty ? state : null;
        }
        catch (JsonException)
        {
            // a broken file is no session: the client signs in again with a new code
            return null;
        }
    }

    public async Task SaveAsync(ClientState state, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_folder);
        var temporary = Path.Combine(_folder, $"{FileName}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(temporary, NewFile()))
            {
                await JsonSerializer.SerializeAsync(stream, state, JsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, FilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        if (File.Exists(FilePath))
            File.Delete(FilePath);

        return Task.CompletedTask;
    }

    // the rights are set when the file is made, so it is never readable for others, not even for a moment
    private static FileStreamOptions NewFile()
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        return options;
    }
}
