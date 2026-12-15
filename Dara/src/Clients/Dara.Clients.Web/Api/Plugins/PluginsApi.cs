using System.Net.Http.Headers;
using System.Text.Json;
using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Values;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Clients.Web.Api.Plugins;

// plugins the caller may read: the list, upload of a plugin and of a release (a form with the .dll and the antiforgery
// token; 400 plugin_rejected lists the problems of the file, 413 file_too_large), name and description, removal, and the
// documentation of the current release
public sealed class PluginsApi(PanelHttp http, AntiforgeryTokenStore antiforgery)
{
    // installable lists the plugins the client of actAs (or the acting client) may install
    public Task<ApiResult<List<PluginSummaryResponse>>> GetListAsync(Guid? serverId = null, bool installable = false, Guid? actAs = null,
        CancellationToken cancellation = default)
        => http.GetListAsync<PluginSummaryResponse>(PluginRoutes.Plugins(serverId, installable), cancellation, actAs);

    // without serverId the plugin goes to the default storage server
    public Task<ApiResult<CreatedResponse>> AddAsync(string fileName, byte[] content, string? name = null, string? description = null,
        Guid? serverId = null, CancellationToken cancellation = default)
        => antiforgery.SendFormAsync<CreatedResponse>(() => Form(PluginRoutes.Plugins(), fileName, content,
            (PluginFormFields.Name, name), (PluginFormFields.Description, description), (PluginFormFields.ServerId, serverId?.ToString())),
            cancellation);

    public Task<ApiResult<PluginDetailsResponse>> GetAsync(Guid pluginId, Guid? actAs = null, CancellationToken cancellation = default)
        => http.GetAsync<PluginDetailsResponse>(PluginRoutes.Plugin(pluginId), cancellation, actAs);

    public Task<ApiResult> ChangeAsync(Guid pluginId, ChangePluginRequest request, CancellationToken cancellation = default)
        => http.PatchAsync(PluginRoutes.Plugin(pluginId), request, cancellation);

    public Task<ApiResult> RemoveAsync(Guid pluginId, CancellationToken cancellation = default)
        => http.DeleteAsync(PluginRoutes.Plugin(pluginId), cancellation);

    // a new release from a .dll, optionally with its documentation
    public Task<ApiResult<CreatedResponse>> UploadReleaseAsync(Guid pluginId, string fileName, byte[] content,
        ChangeDocumentationRequest? documentation = null, CancellationToken cancellation = default)
        => antiforgery.SendFormAsync<CreatedResponse>(() => Form(PluginRoutes.Releases(pluginId), fileName, content,
            (PluginFormFields.Documentation, documentation is null ? null : JsonSerializer.Serialize(documentation, PanelJson.Options))),
            cancellation);

    // the whole documentation of the current release
    public Task<ApiResult> ChangeDocumentationAsync(Guid pluginId, ChangeDocumentationRequest request, CancellationToken cancellation = default)
        => http.PutAsync(PluginRoutes.Documentation(pluginId), request, cancellation);

    // the form of an upload; fields without a value are left out, the request is built again for each try
    private static HttpRequestMessage Form(string url, string fileName, byte[] content, params (string Name, string? Value)[] fields)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
            if (!string.IsNullOrWhiteSpace(value))
                form.Add(new StringContent(value), name);

        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, PluginFormFields.File, fileName);
        return new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
    }
}
