using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Sdk.Api.Identity;

// the clients of the account of the caller; only the panel changes them and makes their codes
public sealed class ClientsApi
{
    private readonly DaraHttpClient _http;

    internal ClientsApi(DaraHttpClient http)
    {
        _http = http;
    }

    public Task<ListResponse<ClientResponse>> ListAsync(bool includeRevoked = false, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<ClientResponse>>(ClientRoutes.Clients(includeRevoked), cancellationToken);
    }

    // the client of this session
    public Task<ClientResponse> GetMeAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ClientResponse>(ClientRoutes.Me, cancellationToken);
    }

    public Task<ClientResponse> GetAsync(Guid clientId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ClientResponse>(ClientRoutes.Client(clientId), cancellationToken);
    }
}
