using Dara.Contracts.Groups.Responses;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.RegenerateJoinCode;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;

namespace Dara.Api.Modules.Groups.Mapping;

public static class GroupResponses
{
    public static GroupSummaryResponse ToResponse(this MemberGroupDto group)
    {
        return new GroupSummaryResponse(group.GroupId, group.Name, group.OwnerId, group.OwnerName, group.IsOwner, group.MemberCount);
    }

    // the module gives the join code only to the owner
    public static GroupResponse ToResponse(this GroupDto group)
    {
        return new GroupResponse(
            group.GroupId,
            group.Name,
            group.OwnerId,
            group.OwnerName,
            group.IsOwner,
            group.JoinCode is null ? null : new JoinCodeResponse(group.JoinCode, group.JoinCodeExpiresAt),
            group.AgentConfigurationId,
            group.CreatedAt,
            group.Members.Select(m => m.ToResponse()).ToList());
    }

    public static GroupMemberResponse ToResponse(this GroupMemberDto member)
    {
        return new GroupMemberResponse(member.MemberId, member.Name, member.Kind, member.IsRevoked, member.IsOwner, member.ToolCount,
            member.IsConnected);
    }

    public static CreateGroupResponse ToResponse(this CreateGroupResult result)
    {
        return new CreateGroupResponse(result.GroupId, result.JoinCode);
    }

    public static JoinCodeResponse ToResponse(this RegenerateJoinCodeResult result)
    {
        return new JoinCodeResponse(result.JoinCode, result.ExpiresAt);
    }

    // every field is null for a group without an agent
    public static GroupAgentResponse ToResponse(this GroupAgentDto agent)
    {
        return new GroupAgentResponse(agent.AgentConfigurationId, agent.Name, agent.ProviderName, agent.ModelName);
    }
}
