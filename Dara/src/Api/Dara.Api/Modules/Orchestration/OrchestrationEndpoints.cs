using System.Security.Claims;
using System.Text.Json;
using Dara.Api.Common.Authentication;
using Dara.Api.Common.Authorization;
using Dara.Api.Common.Errors;
using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Application;
using Dara.Modules.Orchestration.Application;
using Dara.Modules.Orchestration.Application.AgentRuns.ApproveExecutionPlan;
using Dara.Modules.Orchestration.Application.AgentRuns.CancelAgentRun;
using Dara.Modules.Orchestration.Application.AgentRuns.GetAgentRun;
using Dara.Modules.Orchestration.Application.AgentRuns.GetAuthorAgentRuns;
using Dara.Modules.Orchestration.Application.AgentRuns.RejectExecutionPlan;
using Dara.Modules.Orchestration.Application.AgentRuns.ReportPlanStepResult;
using Dara.Modules.Orchestration.Application.Groups.EditApiKey;
using Dara.Modules.Orchestration.Application.Groups.EditChatClientProviderName;
using Dara.Modules.Orchestration.Application.Groups.EditClientModelName;
using Dara.Modules.Orchestration.Application.Groups.EditEndpoint;
using Dara.Modules.Orchestration.Application.Groups.EditPromptMessagePrefix;
using Dara.Modules.Orchestration.Application.Groups.GetGroupAgentSettings;
using Dara.Contracts.Auth;
using Dara.Contracts.Groups;
using Dara.Contracts.Orchestration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Dara.Api.Modules.Orchestration;

// the author of a prompt reads, decides and cancels its agent run (the panel of its account does the same for it), the client a step went to sends its result (client
// token); the panel of the owner of a group reads and edits its agent settings (panel cookie, as the owner client of
// the group until TASK-ENG-030)
public static class OrchestrationEndpoints
{
    // a result or a decision may lose on the version of the run against the ack of the step or a disconnect
    private const int MaxRunAttempts = 3;

    public static IEndpointRouteBuilder MapOrchestrationEndpoints(this IEndpointRouteBuilder app)
    {
        var runs = app.MapGroup(AgentRunRoutes.AgentRuns)
            .RequireAuthorization(AuthPolicies.Client)
            .AddEndpointFilter<DomainProblems>();
        runs.MapGet("/{agentRunId:guid}", GetAgentRunAsync);
        runs.MapPost("/{agentRunId:guid}/approve", ApproveAsync);
        runs.MapPost("/{agentRunId:guid}/reject", RejectAsync);
        runs.MapPost("/{agentRunId:guid}/cancel", CancelAsync);

        var clientRuns = app.MapGroup(AuthRoutes.AccountClientsGroup + "/{clientId:guid}/agent-runs")
            .RequireAuthorization(AuthPolicies.Account)
            .AddEndpointFilter<DomainProblems>();
        clientRuns.MapGet("/", ListClientRunsAsync);
        clientRuns.MapGet("/{agentRunId:guid}", GetClientRunAsync);
        clientRuns.MapPost("/{agentRunId:guid}/approve", ApproveAsClientAsync);
        clientRuns.MapPost("/{agentRunId:guid}/reject", RejectAsClientAsync);
        clientRuns.MapPost("/{agentRunId:guid}/cancel", CancelAsClientAsync);

        app.MapGroup(AgentRunRoutes.Steps)
            .RequireAuthorization(AuthPolicies.Client)
            .AddEndpointFilter<DomainProblems>()
            .MapPost("/{stepId:guid}/result", SubmitStepResultAsync);

        // a change of the settings needs the permission on the group (its owner through the relations, ADR-0035); the
        // commands keep their own owner rule
        var settings = app.MapGroup(GroupRoutes.AccountGroups + "/{groupId:guid}/agent-settings")
            .RequireAuthorization(AuthPolicies.Account)
            .AddEndpointFilter<DomainProblems>();
        settings.MapGet("/", GetSettingsAsync);
        settings.MapPut("/prompt-prefix", EditPromptPrefixAsync).RequirePermission(GroupPermission.Configure, "groupId");
        settings.MapPut("/provider", EditProviderAsync).RequirePermission(GroupPermission.Configure, "groupId");
        settings.MapPut("/model", EditModelAsync).RequirePermission(GroupPermission.Configure, "groupId");
        settings.MapPut("/endpoint", EditEndpointAsync).RequirePermission(GroupPermission.Configure, "groupId");
        settings.MapPut("/api-key", EditApiKeyAsync).RequirePermission(GroupPermission.Configure, "groupId");

        return app;
    }

    // another client than the author gets 404, as for a missing run
    private static async Task<IResult> GetAgentRunAsync(Guid agentRunId, ClaimsPrincipal user, [FromServices] IOrchestrationModule orchestration)
    {
        var run = await orchestration.ExecuteQueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(agentRunId, user.ClientId()));
        return run is null ? DomainProblems.NotFound($"AgentRun {agentRunId} was not found") : TypedResults.Ok(run.ToSnapshot());
    }

    private static async Task<IResult> ApproveAsync(Guid agentRunId, ClaimsPrincipal user, [FromServices] IServiceScopeFactory scopes)
    {
        await ExecuteOnRunAsync(scopes, new ApproveExecutionPlanCommand(agentRunId, user.ClientId()));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> RejectAsync(Guid agentRunId, ClaimsPrincipal user, [FromServices] IServiceScopeFactory scopes)
    {
        await ExecuteOnRunAsync(scopes, new RejectExecutionPlanCommand(agentRunId, user.ClientId()));
        return TypedResults.NoContent();
    }

    // steps not sent yet never run, a step already on its client still records its result
    private static async Task<IResult> CancelAsync(Guid agentRunId, ClaimsPrincipal user, [FromServices] IServiceScopeFactory scopes)
    {
        await ExecuteOnRunAsync(scopes, new CancelAgentRunCommand(agentRunId, user.ClientId()));
        return TypedResults.NoContent();
    }

    // the panel reads and decides as the client of its account that authored the run
    private static async Task<IResult> ListClientRunsAsync(Guid clientId, Guid? groupId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting,
        [FromServices] IOrchestrationModule orchestration)
    {
        var client = await acting.FromPanelAsync(user, clientId);
        var runs = await orchestration.ExecuteQueryAsync<GetAuthorAgentRunsQuery, List<AuthorAgentRunDto>>(new GetAuthorAgentRunsQuery(client.ClientId, groupId));
        return TypedResults.Ok(runs.Select(r => r.ToResponse()).ToList());
    }

    private static async Task<IResult> GetClientRunAsync(Guid clientId, Guid agentRunId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting,
        [FromServices] IOrchestrationModule orchestration)
    {
        var client = await acting.FromPanelAsync(user, clientId);
        var run = await orchestration.ExecuteQueryAsync<GetAgentRunQuery, AgentRunDto?>(new GetAgentRunQuery(agentRunId, client.ClientId));
        return run is null ? DomainProblems.NotFound($"AgentRun {agentRunId} was not found") : TypedResults.Ok(run.ToSnapshot());
    }

    private static async Task<IResult> ApproveAsClientAsync(Guid clientId, Guid agentRunId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting,
        [FromServices] IServiceScopeFactory scopes)
    {
        var client = await acting.FromPanelAsync(user, clientId);
        await ExecuteOnRunAsync(scopes, new ApproveExecutionPlanCommand(agentRunId, client.ClientId));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> RejectAsClientAsync(Guid clientId, Guid agentRunId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting,
        [FromServices] IServiceScopeFactory scopes)
    {
        var client = await acting.FromPanelAsync(user, clientId);
        await ExecuteOnRunAsync(scopes, new RejectExecutionPlanCommand(agentRunId, client.ClientId));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> CancelAsClientAsync(Guid clientId, Guid agentRunId, ClaimsPrincipal user, [FromServices] ActingClientResolver acting,
        [FromServices] IServiceScopeFactory scopes)
    {
        var client = await acting.FromPanelAsync(user, clientId);
        await ExecuteOnRunAsync(scopes, new CancelAgentRunCommand(agentRunId, client.ClientId));
        return TypedResults.NoContent();
    }

    // the body is checked first, then the step: an unknown step and a step of another client look the same (404), a
    // step that takes no result any more is 409 (TASK-ENG-046-D05)
    private static async Task<IResult> SubmitStepResultAsync(Guid stepId, StepResultRequest request, ClaimsPrincipal user,
        [FromServices] IServiceScopeFactory scopes)
    {
        if (InvalidResult(request) is { } reason)
            return DomainProblems.Problem(StatusCodes.Status400BadRequest, StepResultErrorCodes.InvalidResult, reason);

        var clientId = user.ClientId();
        if (request.Succeeded)
            await ExecuteOnRunAsync(scopes, new CompletePlanStepCommand(stepId, clientId, ResultJson(request)));
        else
            await ExecuteOnRunAsync(scopes, new FailPlanStepCommand(stepId, clientId, request.Error!));

        return TypedResults.NoContent();
    }

    private static async Task<IResult> GetSettingsAsync(Guid groupId, ClaimsPrincipal user, [FromServices] GroupOwnerResolver owners,
        [FromServices] IOrchestrationModule orchestration)
    {
        var owner = await owners.OwnerClientOfAsync(user, groupId);
        var settings = await orchestration.ExecuteQueryAsync<GetGroupAgentSettingsQuery, GroupAgentSettingsDto?>(new GetGroupAgentSettingsQuery(groupId, owner));
        return settings is null ? DomainProblems.NotFound($"Group {groupId} was not found") : TypedResults.Ok(settings.ToSnapshot());
    }

    private static async Task<IResult> EditPromptPrefixAsync(Guid groupId, EditPromptMessagePrefixRequest request, ClaimsPrincipal user,
        [FromServices] GroupOwnerResolver owners, [FromServices] IOrchestrationModule orchestration)
    {
        var owner = await owners.OwnerClientOfAsync(user, groupId);
        await orchestration.ExecuteCommandAsync(new EditPromptMessagePrefixCommand(groupId, owner, request.PromptMessagePrefix));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> EditProviderAsync(Guid groupId, EditChatClientProviderRequest request, ClaimsPrincipal user,
        [FromServices] GroupOwnerResolver owners, [FromServices] IOrchestrationModule orchestration)
    {
        var owner = await owners.OwnerClientOfAsync(user, groupId);
        await orchestration.ExecuteCommandAsync(new EditChatClientProviderNameCommand(groupId, owner, request.ChatClientProviderName));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> EditModelAsync(Guid groupId, EditClientModelRequest request, ClaimsPrincipal user,
        [FromServices] GroupOwnerResolver owners, [FromServices] IOrchestrationModule orchestration)
    {
        var owner = await owners.OwnerClientOfAsync(user, groupId);
        await orchestration.ExecuteCommandAsync(new EditClientModelNameCommand(groupId, owner, request.ClientModelName));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> EditEndpointAsync(Guid groupId, EditEndpointRequest request, ClaimsPrincipal user,
        [FromServices] GroupOwnerResolver owners, [FromServices] IOrchestrationModule orchestration)
    {
        var owner = await owners.OwnerClientOfAsync(user, groupId);
        await orchestration.ExecuteCommandAsync(new EditEndpointCommand(groupId, owner, request.Endpoint));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> EditApiKeyAsync(Guid groupId, EditApiKeyRequest request, ClaimsPrincipal user,
        [FromServices] GroupOwnerResolver owners, [FromServices] IOrchestrationModule orchestration)
    {
        var owner = await owners.OwnerClientOfAsync(user, groupId);
        await orchestration.ExecuteCommandAsync(new EditApiKeyCommand(groupId, owner, request.ApiKey));
        return TypedResults.NoContent();
    }

    // each attempt reads the run again in a scope of its own, a failed save leaves its scope with a stale copy
    private static async Task ExecuteOnRunAsync<TCommand>(IServiceScopeFactory scopes, TCommand command) where TCommand : ICommand
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<IOrchestrationModule>().ExecuteCommandAsync(command);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxRunAttempts)
            {
                // another change of the run was saved first, the next attempt sees it
            }
        }
    }

    private static string? InvalidResult(StepResultRequest request)
    {
        if (request.Succeeded)
        {
            var resultJson = ResultJson(request);
            return resultJson?.Length > StepResultLimits.MaxResultJsonLength ? $"Result is longer than {StepResultLimits.MaxResultJsonLength}" : null;
        }

        if (string.IsNullOrWhiteSpace(request.Error))
            return "a failed step needs Error";
        return request.Error.Length > StepResultLimits.MaxErrorLength ? $"Error is longer than {StepResultLimits.MaxErrorLength}" : null;
    }

    // a missing result and json null both stand for a function without a result
    private static string? ResultJson(StepResultRequest request)
    {
        return request.Result is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) } result ? result.GetRawText() : null;
    }
}
