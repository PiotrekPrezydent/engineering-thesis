using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Clients.Sdk.Api.Plugins;

// the file servers the caller may use, the default one included; AuthConfig is never in an answer. Only the panel changes,
// scans and removes a server
public sealed class StorageServersApi
{
    private readonly DaraHttpClient _http;

    internal StorageServersApi(DaraHttpClient http)
    {
        _http = http;
    }

    public Task<ListResponse<StorageServerResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<StorageServerResponse>>(StorageServerRoutes.StorageServers, cancellationToken);
    }

    // the account of the caller becomes the owner
    public Task<CreatedResponse> RegisterAsync(RegisterStorageServerRequest request, CancellationToken cancellationToken = default)
    {
        return _http.SendForAsync<CreatedResponse>(HttpMethod.Post, StorageServerRoutes.StorageServers, request, cancellationToken);
    }

    public Task<StorageServerResponse> GetAsync(Guid serverId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<StorageServerResponse>(StorageServerRoutes.StorageServer(serverId), cancellationToken);
    }
}
