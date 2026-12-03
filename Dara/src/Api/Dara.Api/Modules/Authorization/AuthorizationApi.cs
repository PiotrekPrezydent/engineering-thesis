using Dara.Api.Common.Seeding;
using Dara.Api.Modules.Authorization.Seeding;

namespace Dara.Api.Modules.Authorization;

// what the host adds for the authorization module: its http endpoints and the seed type of the administrator of
// the server (ServerAdmins); the check of marked endpoints and hub methods is in Common/Authorization and Common/Hubs/AuthorizationHubFilter
public static class AuthorizationApi
{
    public static void AddAuthorizationApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddSeedType<ServerAdmin, ServerAdminSeedHandler>();
    }

    public static void MapAuthorizationApi(this WebApplication app)
    {
        app.MapAuthorizationEndpoints();
    }
}
