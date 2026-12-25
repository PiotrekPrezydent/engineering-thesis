using Dara.Api.Authorization;

namespace Dara.Api.Extensions;

// what the host checks itself before it calls a module: the acting client of the request and the permission of a
// route; the policies of the ways of signing in are in AuthenticationExtensions
public static class AuthorizationExtensions
{
    public static WebApplicationBuilder AddDaraAuthorization(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<RelationMessages>();
        builder.Services.AddScoped<PermissionChecker>();

        return builder;
    }

    // after UseAuthorization, so a request without a session gets 401 before anything else
    public static WebApplication UseActingClient(this WebApplication app)
    {
        app.UseMiddleware<ActingClientMiddleware>();
        return app;
    }
}
