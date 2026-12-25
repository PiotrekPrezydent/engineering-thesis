using Dara.Api.Authorization;
using Dara.Api.Modules.Groups;
using Dara.Api.Modules.Groups.Endpoints;

namespace Dara.Api.Extensions;

// what the host adds for the groups module: the rate limits of the join codes and the prompts, and the http endpoints of groups, agent
// runs, tool calls, api keys and configurations of the agent
public static class GroupsApi
{
    // attempts to join a group count per account, so more clients of one account give no more guesses of a code
    public const string JoinCodeRateLimit = "join-code";

    public static WebApplicationBuilder AddGroupsApi(this WebApplicationBuilder builder)
    {
        builder.AddAttemptLimit(JoinCodeRateLimit, "Auth:JoinCodePermitsPerMinute", 10,
            context => ActingClient.Of(context).UserId.ToString());

        // a prompt spends the key of the group owner; messages in the channel Chat have no limit
        var promptPermits = builder.GetPermits("Auth:PromptPermitsPerMinute", 10);
        builder.Services.AddSingleton(_ => new PromptLimiter(promptPermits));
        return builder;
    }

    public static WebApplication MapGroupsApi(this WebApplication app)
    {
        app.MapGroupEndpoints();
        app.MapAgentRunEndpoints();
        app.MapToolCallEndpoints();
        app.MapAgentOwnerEndpoints();
        return app;
    }
}
