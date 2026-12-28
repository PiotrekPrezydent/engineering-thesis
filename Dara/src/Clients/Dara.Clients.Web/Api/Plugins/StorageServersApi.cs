using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Clients.Web.Api.Plugins;

// storage servers of plugin files: the default one and those the caller has a relation to; credentials are only written
public sealed class StorageServersApi(PanelHttp http)
{
    public Task<ApiResult<List<StorageServerResponse>>> GetListAsync(CancellationToken cancellation = default)
        => http.GetListAsync<StorageServerResponse>(StorageServerRoutes.StorageServers, cancellation);

    // 400 unknown_storage_type
    public Task<ApiResult<CreatedResponse>> RegisterAsync(RegisterStorageServerRequest request, CancellationToken cancellation = default)
        => http.PostAsync<CreatedResponse>(StorageServerRoutes.StorageServers, request, cancellation);

    public Task<ApiResult<StorageServerResponse>> GetAsync(Guid serverId, CancellationToken cancellation = default)
        => http.GetAsync<StorageServerResponse>(StorageServerRoutes.StorageServer(serverId), cancellation);

    public Task<ApiResult> ChangeAsync(Guid serverId, ChangeStorageServerRequest request, CancellationToken cancellation = default)
        => http.PatchAsync(StorageServerRoutes.StorageServer(serverId), request, cancellation);

    // 409 storage_server_in_use, default_storage_server
    public Task<ApiResult> RemoveAsync(Guid serverId, CancellationToken cancellation = default)
        => http.DeleteAsync(StorageServerRoutes.StorageServer(serverId), cancellation);

    public Task<ApiResult<StorageServerScanResponse>> GetScanAsync(Guid serverId, CancellationToken cancellation = default)
        => http.GetAsync<StorageServerScanResponse>(StorageServerRoutes.Scan(serverId), cancellation);

    // 409 storage_server_scanned_recently
    public Task<ApiResult> ScanAsync(Guid serverId, CancellationToken cancellation = default)
        => http.PostAsync(StorageServerRoutes.Scan(serverId), null, cancellation);
}
