namespace Dara.Server.Modules.Groups.Application.Groups.GetMemberGroupDetails;

// the join code only for the owner
public record MemberGroupDetailsDto(Guid GroupId, string Name, Guid OwnerId, string OwnerName, bool IsOwner, string? JoinCode,
    List<GroupMemberDto> Members);

public record GroupMemberDto(Guid MemberId, string Name, bool IsRevoked, bool IsOwner);
