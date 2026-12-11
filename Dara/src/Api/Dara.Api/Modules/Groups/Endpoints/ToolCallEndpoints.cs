using System.Text;
using System.Text.Json;
using Dara.Api.Authorization;
using Dara.Api.Modules.Groups.Mapping;
using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Groups.Values;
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

    // a call that no longer waits (rejected, timed out, cancelled, a second result) 409 tool_call_not_awaiting
    private static async Task<Results<NoContent, ProblemHttpResult>> ReportToolCallResultAsync(Guid toolCallId,
        ReportToolCallResultRequest request, ActingClient acting, IGroupsModule groups)
    {
        var invalid = ValidateResult(request);
        if (invalid is not null)
            return invalid;

        await groups.ExecuteCommandAsync(new ReportToolCallResultCommand(toolCallId, acting.ClientId, request.Succeeded,
            request.ResultJson, request.Error));
        return TypedResults.NoContent();
    }

    // the device ran nothing; a call that no longer waits 409 tool_call_not_awaiting
    private static async Task<Results<NoContent, ProblemHttpResult>> RejectToolCallAsync(Guid toolCallId, RejectToolCallRequest request,
        ActingClient acting, IGroupsModule groups)
    {
        if (request.Reason.Length > ToolCallResultLimits.MaxErrorLength)
            return InvalidResult($"the reason is longer than {ToolCallResultLimits.MaxErrorLength} characters");

        await groups.ExecuteCommandAsync(new RejectToolCallCommand(toolCallId, acting.ClientId, request.Reason));
        return TypedResults.NoContent();
    }

    // the result is json within ToolCallResultLimits (bytes of utf-8), the error within its length
    private static ProblemHttpResult? ValidateResult(ReportToolCallResultRequest request)
    {
        if (request.Error is { Length: > ToolCallResultLimits.MaxErrorLength })
            return InvalidResult($"the error is longer than {ToolCallResultLimits.MaxErrorLength} characters");

        if (request.ResultJson is null)
            return null;

        if (Encoding.UTF8.GetByteCount(request.ResultJson) > ToolCallResultLimits.MaxResultJsonLength)
            return InvalidResult($"the result is larger than {ToolCallResultLimits.MaxResultJsonLength} bytes");

        try
        {
            using var _ = JsonDocument.Parse(request.ResultJson);
            return null;
        }
        catch (JsonException)
        {
            return InvalidResult("the result is not json");
        }
    }

    private static ProblemHttpResult InvalidResult(string detail)
    {
        return ApiProblems.BadRequest(GroupsErrorCodes.InvalidToolCallResult, detail);
    }
}
