using Dara.Api.Modules.Groups;

namespace Dara.Api.Extensions;

// the http endpoints of the groups module
public static class GroupsApi
{
    public static WebApplication MapGroupsApi(this WebApplication app)
    {
        app.MapGroupsEndpoints();
        return app;
    }
}
