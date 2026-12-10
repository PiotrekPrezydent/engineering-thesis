namespace Dara.Contracts.Groups.Responses;

// the join code only when the caller is the owner
public record GroupResponse(
    Guid GroupId,
    string Name,
    Guid OwnerId,
    string OwnerName,
    bool IsOwner,
    JoinCodeResponse? JoinCode,
    Guid? AgentConfigurationId,
    DateTime CreatedAt,
    IReadOnlyList<GroupMemberResponse> Members);
