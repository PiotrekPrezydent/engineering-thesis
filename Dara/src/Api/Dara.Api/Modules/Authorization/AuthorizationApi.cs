namespace Dara.Api.Modules.Authorization;

// what the host adds for the authorization module: its http endpoints; the check of marked endpoints and hub methods is in Common/Authorization and Common/Hubs/AuthorizationHubFilter
public static class AuthorizationApi
{
    public static void AddAuthorizationApi(this WebApplicationBuilder builder)
    {
    }

    public static void MapAuthorizationApi(this WebApplication app)
    {
        app.MapAuthorizationEndpoints();
    }
}
