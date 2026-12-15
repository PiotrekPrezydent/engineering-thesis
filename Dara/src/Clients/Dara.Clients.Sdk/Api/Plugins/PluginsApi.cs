using System.Text;
using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Dara.Contracts.Plugins.Values;

namespace Dara.Clients.Sdk.Api.Plugins;

// plugins, their releases and documentation, and the file of a release; a file that is not a valid plugin is refused
// with plugin_rejected and DaraApiException.Problems says why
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

    // without a server the plugin goes to the default one; the documentation is the json of ChangeDocumentationRequest
    public async Task<CreatedResponse> AddAsync(Guid? serverId, string? name, Stream file, string fileName,
        Stream? documentation = null, string? description = null, CancellationToken cancellationToken = default)
    {
        var fields = new List<KeyValuePair<string, string?>>
        {
            new(PluginFormFields.ServerId, serverId?.ToString()),
            new(PluginFormFields.Name, name),
            new(PluginFormFields.Description, description),
            new(PluginFormFields.Documentation, await ReadTextAsync(documentation, cancellationToken))
        };

        return await _http.PostMultipartAsync<CreatedResponse>(PluginRoutes.Prefix, fields, PluginFormFields.File,
            await ReadBytesAsync(file, cancellationToken), fileName, cancellationToken);
    }

    // a new release becomes the current one
    public async Task<CreatedResponse> UploadReleaseAsync(Guid pluginId, Stream file, string fileName, Stream? documentation = null,
        CancellationToken cancellationToken = default)
    {
        var fields = new List<KeyValuePair<string, string?>>
        {
            new(PluginFormFields.Documentation, await ReadTextAsync(documentation, cancellationToken))
        };

        return await _http.PostMultipartAsync<CreatedResponse>(PluginRoutes.Releases(pluginId), fields, PluginFormFields.File,
            await ReadBytesAsync(file, cancellationToken), fileName, cancellationToken);
    }

    public Task<PluginDetailsResponse> GetAsync(Guid pluginId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<PluginDetailsResponse>(PluginRoutes.Plugin(pluginId), cancellationToken);
    }

    // null leaves the field as it is
    public Task ChangeAsync(Guid pluginId, ChangePluginRequest request, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Patch, PluginRoutes.Plugin(pluginId), request, cancellationToken);
    }

    public Task RemoveAsync(Guid pluginId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Delete, PluginRoutes.Plugin(pluginId), null, cancellationToken);
    }

    // the whole documentation of the current release
    public Task ChangeDocumentationAsync(Guid pluginId, IReadOnlyList<MethodDocumentationRequest> methods,
        CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Put, PluginRoutes.Documentation(pluginId), new ChangeDocumentationRequest(methods),
            cancellationToken);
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
