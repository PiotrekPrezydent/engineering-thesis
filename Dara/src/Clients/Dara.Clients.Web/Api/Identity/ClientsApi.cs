using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Web.Api.Identity;

// the clients of the account: the list, the client of the session (or of X-Act-As), names, revoking and one-time codes
public sealed class ClientsApi(PanelHttp http)
{
    public Task<ApiResult<List<ClientResponse>>> GetListAsync(bool includeRevoked = true, CancellationToken cancellation = default)
        => http.GetListAsync<ClientResponse>(ClientRoutes.Clients(includeRevoked), cancellation);

    // the api has no read of one client, so the client is found in the list of the account (revoked ones included)
    public async Task<ApiResult<ClientResponse>> FindAsync(Guid clientId, CancellationToken cancellation = default)
    {
        var result = await GetListAsync(includeRevoked: true, cancellation);
        if (!result.Ok)
            return ApiResult<ClientResponse>.Fail(result.Problem!);
        return result.Value?.FirstOrDefault(c => c.ClientId == clientId) is { } client
            ? ApiResult<ClientResponse>.Success(client, result.Status)
            : ApiResult<ClientResponse>.Fail(ApiProblem.Local("This client does not exist.") with { Status = 404 });
    }

    // the client the call acts for: the acting client, PanelHttp.MainClient for the main one, or the given one
    public Task<ApiResult<ClientResponse>> GetMeAsync(Guid? actAs = null, CancellationToken cancellation = default)
        => http.GetAsync<ClientResponse>(ClientRoutes.Me, cancellation, actAs);

    public Task<ApiResult> RenameAsync(Guid clientId, string name, CancellationToken cancellation = default)
        => http.PatchAsync(ClientRoutes.Client(clientId), new RenameClientRequest(name), cancellation);

    // 409 main_client for the main client of the account
    public Task<ApiResult> RevokeAsync(Guid clientId, CancellationToken cancellation = default)
        => http.PostAsync(ClientRoutes.Revoke(clientId), null, cancellation);

    // a code for a new client
    public Task<ApiResult<ClientCodeResponse>> CreateRegistrationCodeAsync(CancellationToken cancellation = default)
        => http.PostAsync<ClientCodeResponse>(ClientRoutes.RegistrationCodes, null, cancellation);

    // a code for a new copy of the app of an existing client; 409 client_revoked
    public Task<ApiResult<ClientCodeResponse>> IssueLoginCodeAsync(Guid clientId, CancellationToken cancellation = default)
        => http.PostAsync<ClientCodeResponse>(ClientRoutes.LoginCodes(clientId), null, cancellation);
}
