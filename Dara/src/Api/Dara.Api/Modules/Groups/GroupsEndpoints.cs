using Dara.Api.Modules.Contracts;
using Dara.Modules.Groups.Application;

#pragma warning disable CS1998 // the handlers stay empty until the module answers

namespace Dara.Api.Modules.Groups;

// the groups the caller has access to, joining with a code, leaving and the messages of a group
public static class GroupsEndpoints
{
    public static IEndpointRouteBuilder MapGroupsEndpoints(this IEndpointRouteBuilder app)
    {
        var groups = app.MapGroup("/groups").RequireAuthorization();

        groups.MapGet("", ListGroupsAsync);
        groups.MapPost("", CreateGroupAsync);
        groups.MapGet("/{groupId:guid}", GetGroupAsync);
        groups.MapDelete("/{groupId:guid}", DeleteGroupAsync);
        groups.MapPost("/{groupId:guid}/join", JoinGroupAsync);
        groups.MapPost("/{groupId:guid}/leave", LeaveGroupAsync);
        groups.MapGet("/{groupId:guid}/messages", ListMessagesAsync);
        groups.MapPost("/{groupId:guid}/messages", PostMessageAsync);

        return app;
    }

    private static async Task<IResult> ListGroupsAsync(IGroupsModule module, Guid clientId, [AsParameters] ListGroupsRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> CreateGroupAsync(IGroupsModule module, Guid clientId, CreateGroupRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> GetGroupAsync(IGroupsModule module, Guid clientId, [AsParameters] GetGroupRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> DeleteGroupAsync(IGroupsModule module, Guid clientId, [AsParameters] DeleteGroupRequest request)
    {
        return TypedResults.Ok();
    }

    // joins with the code of the group
    private static async Task<IResult> JoinGroupAsync(IGroupsModule module, Guid clientId, Guid groupId, JoinGroupRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> LeaveGroupAsync(IGroupsModule module, Guid clientId, [AsParameters] LeaveGroupRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> ListMessagesAsync(IGroupsModule module, Guid clientId, [AsParameters] ListGroupMessagesRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> PostMessageAsync(IGroupsModule module, Guid clientId, Guid groupId, PostGroupMessageRequest request)
    {
        return TypedResults.Ok();
    }
}
