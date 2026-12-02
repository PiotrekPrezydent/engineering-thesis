namespace Dara.Shared.Contracts.Groups;

// what the panel reads of the groups of a client of its account
public record GroupSummaryResponse(Guid GroupId, string Name, Guid OwnerId, string OwnerName, bool IsOwner, int MemberCount);

// the join code only when the client is the owner
public record GroupDetailsResponse(Guid GroupId, string Name, Guid OwnerId, string OwnerName, bool IsOwner, string? JoinCode,
    IReadOnlyList<GroupMemberResponse> Members);

public record GroupMemberResponse(Guid MemberId, string Name, bool IsRevoked, bool IsOwner);

public record GroupMessageResponse(Guid MessageId, Guid AuthorId, string AuthorName, string Content, DateTime SentAt);
