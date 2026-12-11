using Dara.Api.Modules.Authorization.Endpoints;

namespace Dara.Api.Extensions;

// the http endpoints of the authorization module
public static class AuthorizationApi
{
    public static WebApplication MapAuthorizationApi(this WebApplication app)
    {
        app.MapAuthorizationEndpoints();
        return app;
    }
}
