using System.Text;
using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Dara.Contracts.Plugins.Values;

namespace Dara.Clients.Sdk.Api.Plugins;

// plugins with their releases, a new plugin and the file of a release; a file that is not a valid plugin is refused with
// plugin_rejected and DaraApiException.Problems says why. Only the panel changes and removes plugins
public sealed class PluginsApi
{
    private readonly DaraHttpClient _http;

    internal PluginsApi(DaraHttpClient http)
    {
        _http = http;
    }

    // installable: the plugins the caller may install, each with IsInstalled
    public Task<ListResponse<PluginSummaryResponse>> ListAsync(Guid? serverId = null, bool installable = false,
        CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<PluginSummaryResponse>>(PluginRoutes.Plugins(serverId, installable), cancellationToken);
    }

    // the plugin goes to the default file server; the documentation is the json of ChangeDocumentationRequest
    public async Task<CreatedResponse> AddAsync(string? name, Stream file, string fileName,
        Stream? documentation = null, string? description = null, CancellationToken cancellationToken = default)
    {
        var fields = new List<KeyValuePair<string, string?>>
        {
            new(PluginFormFields.Name, name),
            new(PluginFormFields.Description, description),
            new(PluginFormFields.Documentation, await ReadTextAsync(documentation, cancellationToken))
        };

        return await _http.PostMultipartAsync<CreatedResponse>(PluginRoutes.Prefix, fields, PluginFormFields.File,
            await ReadBytesAsync(file, cancellationToken), fileName, cancellationToken);
    }

    public Task<PluginDetailsResponse> GetAsync(Guid pluginId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<PluginDetailsResponse>(PluginRoutes.Plugin(pluginId), cancellationToken);
    }

    // the file of a release of this client by its sha-256; null when the server gives none
    public Task<byte[]?> DownloadFileAsync(string hash, CancellationToken cancellationToken = default)
    {
        return _http.DownloadAsync(PluginFileRoutes.File(hash), cancellationToken);
    }

    // a plugin is a small .dll, so it is read once and sent again as it is when a request is tried again
    private static async Task<byte[]> ReadBytesAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken);
        return memory.ToArray();
    }

    private static async Task<string?> ReadTextAsync(Stream? stream, CancellationToken cancellationToken)
    {
        if (stream is null)
            return null;

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        return await reader.ReadToEndAsync(cancellationToken);
    }
}
