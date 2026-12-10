namespace Dara.Contracts.Groups.Responses;

// Kind is one of ClientKinds; a run takes the tools of connected members only
public record GroupMemberResponse(
    Guid MemberId,
    string Name,
    string Kind,
    bool IsRevoked,
    bool IsOwner,
    int ToolCount,
    bool IsConnected);
