using Dara.Api.Authorization;
using Dara.Api.Extensions;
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
using Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;
using Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.DeleteGroup;
using Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;
using Dara.Modules.Groups.Application.Groups.Commands.LeaveGroup;
using Dara.Modules.Groups.Application.Groups.Commands.RegenerateJoinCode;
using Dara.Modules.Groups.Application.Groups.Commands.RemoveMember;
using Dara.Modules.Groups.Application.Groups.Commands.RenameGroup;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Application.Groups.Queries.GetGroup;
using Dara.Modules.Groups.Application.Groups.Queries.GetGroupAgent;
using Dara.Modules.Groups.Application.Groups.Queries.GetMemberGroups;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Groups.Endpoints;

// the groups of the acting client, their members, messages and chosen agent; the acting client is the owner, member,
// author or editor of every command
public static class GroupEndpoints
{
    public const int DefaultMessageLimit = 50;

    public static IEndpointRouteBuilder MapGroupEndpoints(this IEndpointRouteBuilder app)
    {
        var groups = app.MapGroup(GroupRoutes.Prefix);

        groups.MapGet("", GetMemberGroupsAsync);
        groups.MapPost("", CreateGroupAsync);
        groups.MapGet(GroupRoutes.GroupTemplate, GetGroupAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.GetGroup, "groupId");
        groups.MapPatch(GroupRoutes.GroupTemplate, RenameGroupAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.RenameGroup, "groupId");
        groups.MapDelete(GroupRoutes.GroupTemplate, DeleteGroupAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.DeleteGroup, "groupId");
        // no filter: the caller is not a member yet, the code decides
        groups.MapPost(GroupRoutes.JoinTemplate, JoinGroupAsync).RequireRateLimiting(GroupsApi.JoinCodeRateLimit);
        groups.MapPost(GroupRoutes.LeaveTemplate, LeaveGroupAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.LeaveGroup, "groupId");
        groups.MapDelete(GroupRoutes.MemberTemplate, RemoveMemberAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.RemoveGroupMember, "groupId");
        groups.MapPost(GroupRoutes.JoinCodeTemplate, RegenerateJoinCodeAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.RegenerateGroupJoinCode, "groupId");
        groups.MapGet(GroupRoutes.MessagesTemplate, GetGroupMessagesAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.GetGroupMessages, "groupId");
        groups.MapPost(GroupRoutes.MessagesTemplate, SendGroupMessageAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.SendGroupMessage, "groupId")
            .AddEndpointFilter<LimitPromptsEndpointFilter>();
        groups.MapGet(GroupRoutes.AgentTemplate, GetGroupAgentAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.GetGroupAgentSettings, "groupId");
        groups.MapPut(GroupRoutes.AgentTemplate, ChooseGroupAgentAsync)
            .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.ConfigureGroupAgent, "groupId");

        return app;
    }

    // the module knows the membership, so no lookup of the relations
    private static async Task<Ok<ListResponse<GroupSummaryResponse>>> GetMemberGroupsAsync(ActingClient acting, IGroupsModule groups)
    {
        var items = await groups.ExecuteQueryAsync<GetMemberGroupsQuery, List<MemberGroupDto>>(new GetMemberGroupsQuery(acting.ClientId));
        return TypedResults.Ok(new ListResponse<GroupSummaryResponse>(items.Select(g => g.ToResponse()).ToList()));
    }

    // a client of any kind; it becomes the owner and the first member, the first code does not expire; a client groups do
    // not know yet 409 member_not_ready
    private static async Task<Created<CreateGroupResponse>> CreateGroupAsync(CreateGroupRequest request, ActingClient acting,
        IGroupsModule groups)
    {
        var result = await groups.ExecuteCommandAsync<CreateGroupCommand, CreateGroupResult>(
            new CreateGroupCommand(acting.ClientId, request.Name));

        return TypedResults.Created(GroupRoutes.Group(result.GroupId), result.ToResponse());
    }

    // the join code only for the owner; IsConnected of the members comes from the hub
    private static async Task<Results<Ok<GroupResponse>, ProblemHttpResult>> GetGroupAsync(Guid groupId, ActingClient acting,
        IGroupsModule groups)
    {
        var group = await groups.ExecuteQueryAsync<GetGroupQuery, GroupDto?>(new GetGroupQuery(groupId, acting.ClientId));
        if (group is null)
            return ApiProblems.NotFound();

        return TypedResults.Ok(group.ToResponse());
    }

    private static async Task<NoContent> RenameGroupAsync(Guid groupId, RenameGroupRequest request, ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new RenameGroupCommand(groupId, acting.ClientId, request.Name));
        return TypedResults.NoContent();
    }

    // soft delete; the module aborts the runs in progress afterwards, one command per run
    private static async Task<NoContent> DeleteGroupAsync(Guid groupId, ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new DeleteGroupCommand(groupId, acting.ClientId));
        return TypedResults.NoContent();
    }

    // a wrong or expired code 403, already a member or a revoked client 409, a client groups do not know yet 409
    // member_not_ready
    private static async Task<NoContent> JoinGroupAsync(Guid groupId, JoinGroupRequest request, ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new JoinGroupCommand(groupId, acting.ClientId, request.JoinCode));
        return TypedResults.NoContent();
    }

    // the owner stays while the group has other members (409); leaving an empty group deletes it
    private static async Task<NoContent> LeaveGroupAsync(Guid groupId, ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new LeaveGroupCommand(groupId, acting.ClientId));
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> RemoveMemberAsync(Guid groupId, Guid memberId, ActingClient acting, IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new RemoveMemberCommand(groupId, acting.ClientId, memberId));
        return TypedResults.NoContent();
    }

    // the new code replaces the old one at once; without a date it does not expire
    private static async Task<Ok<JoinCodeResponse>> RegenerateJoinCodeAsync(Guid groupId, RegenerateJoinCodeRequest request,
        ActingClient acting, IGroupsModule groups)
    {
        var code = await groups.ExecuteCommandAsync<RegenerateJoinCodeCommand, JoinCode>(
            new RegenerateJoinCodeCommand(groupId, acting.ClientId, request.ExpiresAt));

        return TypedResults.Ok(code.ToResponse());
    }

    // one channel from the newest message; an unknown channel is 400
    private static async Task<Results<Ok<ListResponse<GroupMessageResponse>>, ProblemHttpResult>> GetGroupMessagesAsync(Guid groupId,
        string? channel, string? cursor, int? limit, IGroupsModule groups)
    {
        MessageChannel? parsed = null;
        if (channel is not null)
        {
            parsed = ParseChannel(channel);
            if (parsed is null)
                return UnknownChannel(channel);
        }

        var page = await groups.ExecuteQueryAsync<GetGroupMessagesQuery, GroupMessagesPage>(
            new GetGroupMessagesQuery(groupId, parsed, cursor, limit ?? DefaultMessageLimit));

        return TypedResults.Ok(page.ToResponse());
    }

    // a prompt in the channel Agent starts a run in the same transaction; without a chosen configuration 409
    // agent_not_configured, with too many plans still generated 409 too_many_runs_planning, above the prompts of an account per minute 429, and nothing is saved. A single
    // message has no route, so Location is the list
    private static async Task<Results<Created<SendGroupMessageResponse>, ProblemHttpResult>> SendGroupMessageAsync(Guid groupId,
        SendGroupMessageRequest request, ActingClient acting, IGroupsModule groups)
    {
        var channel = ParseChannel(request.Channel);
        if (channel is null)
            return UnknownChannel(request.Channel);

        var result = await groups.ExecuteCommandAsync<SendGroupMessageCommand, SendGroupMessageResult>(
            new SendGroupMessageCommand(groupId, acting.ClientId, channel.Value, request.Text));

        return TypedResults.Created(GroupRoutes.Messages(groupId, request.Channel), result.ToResponse());
    }

    // never the key nor the system prompt
    private static async Task<Results<Ok<GroupAgentResponse>, ProblemHttpResult>> GetGroupAgentAsync(Guid groupId, IGroupsModule groups)
    {
        var agent = await groups.ExecuteQueryAsync<GetGroupAgentQuery, GroupAgentDto?>(new GetGroupAgentQuery(groupId));
        if (agent is null)
            return ApiProblems.NotFound();

        return TypedResults.Ok(agent.ToResponse());
    }

    // a configuration of the group owner or null (no agent); one outside the account of the owner 404
    private static async Task<NoContent> ChooseGroupAgentAsync(Guid groupId, ChooseGroupAgentRequest request, ActingClient acting,
        IGroupsModule groups)
    {
        await groups.ExecuteCommandAsync(new ChooseGroupAgentCommand(groupId, acting.ClientId, request.AgentConfigurationId));
        return TypedResults.NoContent();
    }

    // exactly the texts of MessageChannels, not the numbers of the enum
    private static MessageChannel? ParseChannel(string channel)
    {
        return channel switch
        {
            MessageChannels.Chat => MessageChannel.Chat,
            MessageChannels.Agent => MessageChannel.Agent,
            _ => null
        };
    }

    private static ProblemHttpResult UnknownChannel(string channel)
    {
        return ApiProblems.BadRequest(GroupsErrorCodes.InvalidChannel,
            $"'{channel}' is not a channel, use {MessageChannels.Chat} or {MessageChannels.Agent}");
    }
}
