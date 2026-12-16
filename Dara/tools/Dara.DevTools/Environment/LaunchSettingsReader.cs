using System.Text.Json;

namespace Dara.DevTools.Environment;

// the address of a server from the profile http of Properties/launchSettings.json of its project (the first http address
// of applicationUrl): the one place of the ports of Dara.Api (5273) and Dara.Storage.Api (5290)
public static class LaunchSettingsReader
{
    public const string Profile = "http";

    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    // InvalidOperationException with the name of the project when the file or the profile is missing
    public static Uri HttpUrl(string projectFolder)
    {
        var project = Path.GetFileName(projectFolder);
        var file = Path.Combine(projectFolder, "Properties", "launchSettings.json");
        if (!File.Exists(file))
            throw new InvalidOperationException($"{project} has no Properties/launchSettings.json");

        // ReadAllText drops the bom
        using var json = JsonDocument.Parse(File.ReadAllText(file), Options);
        if (!json.RootElement.TryGetProperty("profiles", out var profiles)
            || !profiles.TryGetProperty(Profile, out var profile)
            || !profile.TryGetProperty("applicationUrl", out var urls)
            || urls.ValueKind != JsonValueKind.String)
            throw new InvalidOperationException($"{project}: no applicationUrl in the profile {Profile} of Properties/launchSettings.json");

        var url = urls.GetString()!.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(u => u.StartsWith("http://", StringComparison.OrdinalIgnoreCase));
        return url is null
            ? throw new InvalidOperationException($"{project}: no http address in the profile {Profile} of Properties/launchSettings.json")
            : new Uri(url);
    }
}
