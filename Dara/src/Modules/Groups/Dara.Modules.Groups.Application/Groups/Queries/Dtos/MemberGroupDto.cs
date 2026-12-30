namespace Dara.Modules.Groups.Application.Groups.Queries.Dtos;

// IsOwner says whether the member of the query owns the group; MemberCount leaves out revoked clients
public record MemberGroupDto(Guid GroupId, string Name, Guid OwnerId, string OwnerName, bool IsOwner, int MemberCount);
