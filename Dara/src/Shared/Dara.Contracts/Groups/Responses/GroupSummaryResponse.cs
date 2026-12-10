namespace Dara.Contracts.Groups.Responses;

// IsOwner says whether the caller owns the group
public record GroupSummaryResponse(
    Guid GroupId,
    string Name,
    Guid OwnerId,
    string OwnerName,
    bool IsOwner,
    int MemberCount);
