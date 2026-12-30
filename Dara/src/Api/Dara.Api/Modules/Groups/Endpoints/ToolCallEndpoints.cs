using Dara.Api.Authorization;
using Dara.Api.Modules.Groups.Mapping;
using Dara.Api.Problems;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Http;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.AccessControl;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.RejectToolCall;
using Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetAssignedToolCalls;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetToolCall;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Groups.Endpoints;

// the inbox of a device: the tool calls it runs, their result or rejection; a result and a rejection are guarded by a
// rule of the module (only the executor), not by a permission, so a call of someone else is 404
public static class ToolCallEndpoints
{
    public static IEndpointRouteBuilder MapToolCallEndpoints(this IEndpointRouteBuilder app)
    {
        var calls = app.MapGroup(ToolCallRoutes.Prefix);

        calls.MapGet(ToolCallRoutes.AssignedTemplate, GetAssignedToolCallsAsync);
        calls.MapGet(ToolCallRoutes.ToolCallTemplate, GetToolCallAsync)
            .RequirePermission(GroupsAuth.MemberToolCall, GroupsAuth.Permissions.GetMemberToolCall, "toolCallId");
        calls.MapPost(ToolCallRoutes.ResultTemplate, ReportToolCallResultAsync);
        calls.MapPost(ToolCallRoutes.RejectTemplate, RejectToolCallAsync);

        return app;
    }

    // every waiting call of the acting client from the oldest; changes nothing, so a client asks after every signal and
    // every connection; a Basic client gets an empty list
    private static async Task<Ok<ListResponse<AssignedToolCallResponse>>> GetAssignedToolCallsAsync(ActingClient acting,
        IGroupsModule groups)
    {
        var calls = await groups.ExecuteQueryAsync<GetAssignedToolCallsQuery, List<AssignedToolCallDto>>(
            new GetAssignedToolCallsQuery(acting.ClientId));

        return TypedResults.Ok(new ListResponse<AssignedToolCallResponse>(calls.Select(c => c.ToResponse()).ToList()));
    }

    // the executor and the participants of the run read it, with the result and the error
    private static async Task<Results<Ok<ToolCallResponse>, ProblemHttpResult>> GetToolCallAsync(Guid toolCallId, IGroupsModule groups)
    {
        var call = await groups.ExecuteQueryAsync<GetToolCallQuery, ToolCallDto?>(new GetToolCallQuery(toolCallId));
        if (call is null)
            return ApiProblems.NotFound();

        return TypedResults.Ok(call.ToResponse());
    }

    // a call that no longer waits (rejected, timed out, cancelled, a second result) or whose group the device is gone from 409
    // tool_call_not_awaiting; a result that is no json or is outside ToolCallResultLimits 400 invalid_tool_call_result
    private static async Task<NoContent> ReportToolCallResultAsync(Guid toolCallId,
        ReportToolCallResultRequest request, ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new ReportToolCallResultCommand(toolCallId, acting.ClientId, request.Succeeded,
            request.ResultJson, request.Error));
        return TypedResults.NoContent();
    }

    // the device ran nothing; a call that no longer waits 409 tool_call_not_awaiting
    private static async Task<NoContent> RejectToolCallAsync(Guid toolCallId, RejectToolCallRequest request,
        ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new RejectToolCallCommand(toolCallId, acting.ClientId, request.Reason));
        return TypedResults.NoContent();
    }
}
