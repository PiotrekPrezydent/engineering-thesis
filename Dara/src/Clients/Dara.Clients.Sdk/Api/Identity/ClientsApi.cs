using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Sdk.Api.Identity;

// the clients of the account of the caller and the codes that sign them in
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

    public Task RenameAsync(Guid clientId, string name, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Patch, ClientRoutes.Client(clientId), new RenameClientRequest(name), cancellationToken);
    }

    public Task RevokeAsync(Guid clientId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, ClientRoutes.Revoke(clientId), null, cancellationToken);
    }

    // a code for a new client of the account
    public Task<ClientCodeResponse> CreateRegistrationCodeAsync(CancellationToken cancellationToken = default)
    {
        return _http.SendForAsync<ClientCodeResponse>(HttpMethod.Post, ClientRoutes.RegistrationCodes, null, cancellationToken);
    }

    // a code for a new copy of the app of an existing client
    public Task<ClientCodeResponse> IssueLoginCodeAsync(Guid clientId, CancellationToken cancellationToken = default)
    {
        return _http.SendForAsync<ClientCodeResponse>(HttpMethod.Post, ClientRoutes.LoginCodes(clientId), null, cancellationToken);
    }
}
