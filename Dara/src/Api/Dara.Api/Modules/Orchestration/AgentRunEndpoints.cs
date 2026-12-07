using Dara.Api.Modules.Contracts;
using Dara.Modules.Orchestration.Application;

#pragma warning disable CS1998 // the handlers stay empty until the module answers

namespace Dara.Api.Modules.Orchestration;

// the agent runs the caller has access to
public static class AgentRunEndpoints
{
    public static IEndpointRouteBuilder MapAgentRunEndpoints(this IEndpointRouteBuilder app)
    {
        var runs = app.MapGroup("/agent-runs").RequireAuthorization();

        runs.MapGet("", ListAgentRunsAsync);
        runs.MapGet("/{agentRunId:guid}", GetAgentRunAsync);

        return app;
    }

    private static async Task<IResult> ListAgentRunsAsync(IOrchestrationModule module, Guid clientId, [AsParameters] ListAgentRunsRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> GetAgentRunAsync(IOrchestrationModule module, Guid clientId, [AsParameters] GetAgentRunRequest request)
    {
        return TypedResults.Ok();
    }
}
