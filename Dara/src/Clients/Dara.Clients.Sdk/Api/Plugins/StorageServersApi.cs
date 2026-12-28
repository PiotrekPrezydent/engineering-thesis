using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Clients.Sdk.Api.Plugins;

// the file servers the caller may use, the default one included; AuthConfig is never in an answer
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

    // null leaves the field as it is
    public Task ChangeAsync(Guid serverId, ChangeStorageServerRequest request, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Patch, StorageServerRoutes.StorageServer(serverId), request, cancellationToken);
    }

    public Task RemoveAsync(Guid serverId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Delete, StorageServerRoutes.StorageServer(serverId), null, cancellationToken);
    }

    // how the last scan went and the files that cannot be plugins; only for the ones who may scan the server
    public Task<StorageServerScanResponse> GetScanAsync(Guid serverId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<StorageServerScanResponse>(StorageServerRoutes.Scan(serverId), cancellationToken);
    }

    // looks for new plugin files on the server; OnStorageServerScanEnded of the hub tells the end. 409 storage_server_scanned_recently
    public Task ScanAsync(Guid serverId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, StorageServerRoutes.Scan(serverId), null, cancellationToken);
    }
}
