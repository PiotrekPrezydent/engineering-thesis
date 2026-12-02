namespace Dara.Server.Modules.Groups.Application.Groups.GetMemberGroups;

public record MemberGroupDto(Guid GroupId, string Name, Guid OwnerId, string OwnerName, bool IsOwner, int MemberCount);
