using Dara.Server.Modules.Groups.Application.Groups.GetMemberGroupDetails;
using Dara.Server.Modules.Groups.Application.Groups.GetMemberGroups;
using Dara.Server.Modules.Groups.Application.Messages.GetGroupMessages;
using Dara.Shared.Contracts.Groups;

namespace Dara.Server.Apps.API.Modules.Groups;

public static class GroupContractMapping
{
    public static GroupSummaryResponse ToResponse(this MemberGroupDto group)
    {
        return new GroupSummaryResponse(group.GroupId, group.Name, group.OwnerId, group.OwnerName, group.IsOwner, group.MemberCount);
    }

    public static GroupDetailsResponse ToResponse(this MemberGroupDetailsDto group)
    {
        return new GroupDetailsResponse(group.GroupId, group.Name, group.OwnerId, group.OwnerName, group.IsOwner, group.JoinCode,
            group.Members.Select(m => new GroupMemberResponse(m.MemberId, m.Name, m.IsRevoked, m.IsOwner)).ToList());
    }

    public static GroupMessageResponse ToResponse(this GroupMessageDto message)
    {
        return new GroupMessageResponse(message.MessageId, message.AuthorId, message.AuthorName, message.Content, message.SentAt);
    }
}
