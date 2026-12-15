using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Sdk.Api.Identity;

// the accounts the caller may see, its own included
public sealed class UsersApi
{
    private readonly DaraHttpClient _http;

    internal UsersApi(DaraHttpClient http)
    {
        _http = http;
    }

    public Task<ListResponse<UserSummaryResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<UserSummaryResponse>>(UserRoutes.Users, cancellationToken);
    }

    public Task<UserResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<UserResponse>(UserRoutes.User(userId), cancellationToken);
    }
}
