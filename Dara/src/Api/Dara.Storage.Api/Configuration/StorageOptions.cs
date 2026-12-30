using System.Text;

namespace Dara.Storage.Api.Configuration;

// the section Storage; an empty list of keys refuses every request
public sealed record StorageOptions(string Root, string? PluginsBucket, long MaxObjectBytes, IReadOnlyList<byte[]> ApiKeys)
{
    private const string SectionName = "Storage";
    private const string DefaultRoot = ".data/storage";
    // as much as Dara.Api takes in one upload (Plugins:MaxUploadBytes), so it sends no file this server refuses
    private const long DefaultMaxObjectBytes = 20 * 1024 * 1024;

    public static StorageOptions Read(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var section = configuration.GetSection(SectionName);
        var root = section["Root"];

        // a relative root lies in the content root (the project folder with dotnet run), never in bin
        var fullRoot = Path.GetFullPath(string.IsNullOrWhiteSpace(root) ? DefaultRoot : root, environment.ContentRootPath);
        var keys = (section.GetSection("ApiKeys").Get<string[]>() ?? [])
            .Where(key => !string.IsNullOrEmpty(key))
            .Select(Encoding.UTF8.GetBytes)
            .ToArray();

        return new StorageOptions(fullRoot, section["PluginsBucket"], section.GetValue<long?>("MaxObjectBytes") ?? DefaultMaxObjectBytes, keys);
    }
}
