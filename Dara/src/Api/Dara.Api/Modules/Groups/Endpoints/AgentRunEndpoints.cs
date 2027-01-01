using Dara.Api.Authorization;
using Dara.Api.Modules.Groups.Mapping;
using Dara.Api.Problems;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access.Queries.LookupResources;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.AccessControl;
using Dara.Modules.Groups.Application.AgentRuns.Commands.ApproveExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRun;
using Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRuns;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Groups.Endpoints;

// the agent runs the acting client may read (author, participant, owner of the group) and the decisions about a plan;
// a run starts with a prompt in the channel Agent (GroupEndpoints)
public static class AgentRunEndpoints
{
    public const int DefaultRunLimit = 50;

    public static IEndpointRouteBuilder MapAgentRunEndpoints(this IEndpointRouteBuilder app)
    {
        var runs = app.MapGroup(AgentRunRoutes.Prefix);

        runs.MapGet("", GetAgentRunsAsync);
        runs.MapGet(AgentRunRoutes.AgentRunTemplate, GetAgentRunAsync)
            .RequirePermission(GroupsAuth.AgentRun, GroupsAuth.Permissions.GetAgentRun, "agentRunId");
        runs.MapPost(AgentRunRoutes.ApproveTemplate, ApproveExecutionPlanAsync)
            .RequirePermission(GroupsAuth.AgentRun, GroupsAuth.Permissions.DecideAgentRunPlan, "agentRunId");
        runs.MapPost(AgentRunRoutes.RejectTemplate, RejectExecutionPlanAsync)
            .RequirePermission(GroupsAuth.AgentRun, GroupsAuth.Permissions.DecideAgentRunPlan, "agentRunId");
        runs.MapPost(AgentRunRoutes.CancelTemplate, CancelAgentRunAsync)
            .RequirePermission(GroupsAuth.AgentRun, GroupsAuth.Permissions.CancelAgentRun, "agentRunId");

        return app;
    }

    // a new run shows up here a moment after its relations are written: a list is asked once, without the second check
    private static async Task<Ok<ListResponse<AgentRunSummaryResponse>>> GetAgentRunsAsync(Guid? groupId, string? cursor, int? limit,
        ActingClient acting, IAuthorizationModule authorization, IGroupsModule groups)
    {
        var ids = await authorization.ExecuteQueryAsync<LookupResourcesQuery, IReadOnlyList<Guid>>(
            new LookupResourcesQuery(acting.ClientId, GroupsAuth.AgentRun, GroupsAuth.Permissions.GetAgentRun));
        var page = await groups.ExecuteQueryAsync<GetAgentRunsQuery, AgentRunsPage>(
            new GetAgentRunsQuery(ids.ToList(), groupId, cursor, limit ?? DefaultRunLimit));

        return TypedResults.Ok(page.ToResponse());
    }

    // the plan with its steps, the tokens, the provider and model of the snapshot (never the key, endpoint or system
    // prompt) and the tools and participants frozen at the start
    private static async Task<Results<Ok<AgentRunResponse>, ProblemHttpResult>> GetAgentRunAsync(Guid agentRunId, ActingClient acting,
        IGroupsModule groups)
    {
        var run = await groups.ExecuteQueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(agentRunId, acting.ClientId));
        if (run is null)
            return ApiProblems.NotFound();

        return TypedResults.Ok(run.ToResponse());
    }

    // only in AwaitingApproval, otherwise 409
    private static async Task<NoContent> ApproveExecutionPlanAsync(Guid agentRunId, ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new ApproveExecutionPlanCommand(agentRunId, acting.ClientId));
        return TypedResults.NoContent();
    }

    // only in AwaitingApproval, otherwise 409
    private static async Task<NoContent> RejectExecutionPlanAsync(Guid agentRunId, ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new RejectExecutionPlanCommand(agentRunId, acting.ClientId));
        return TypedResults.NoContent();
    }

    // in PlanGenerating, AwaitingApproval or Executing, otherwise 409; a tool call still waiting ends as Cancelled
    private static async Task<NoContent> CancelAgentRunAsync(Guid agentRunId, ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new CancelAgentRunCommand(agentRunId, acting.ClientId));
        return TypedResults.NoContent();
    }
}
