using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Clients.Web.Api.Identity;

// the accounts the caller may read and the clients of one of them it may see
public sealed class UsersApi(PanelHttp http)
{
    public Task<ApiResult<List<UserSummaryResponse>>> GetListAsync(CancellationToken cancellation = default)
        => http.GetListAsync<UserSummaryResponse>(UserRoutes.Users, cancellation);

    public Task<ApiResult<UserResponse>> GetAsync(Guid userId, CancellationToken cancellation = default)
        => http.GetAsync<UserResponse>(UserRoutes.User(userId), cancellation);
}
