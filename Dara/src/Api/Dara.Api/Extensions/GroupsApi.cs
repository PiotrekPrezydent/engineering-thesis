using Dara.Api.Modules.Groups.Endpoints;

namespace Dara.Api.Extensions;

// the http endpoints of the groups module: groups, agent runs, tool calls, api keys and configurations of the agent
public static class GroupsApi
{
    public static WebApplication MapGroupsApi(this WebApplication app)
    {
        app.MapGroupEndpoints();
        app.MapAgentRunEndpoints();
        app.MapToolCallEndpoints();
        app.MapAgentOwnerEndpoints();
        return app;
    }
}
