namespace Dara.Modules.Groups.Application.Groups.Queries.Dtos;

// the join code and its date only for the owner; no configuration for a group without an agent
public record GroupDto(
    Guid GroupId,
    string Name,
    Guid OwnerId,
    string OwnerName,
    bool IsOwner,
    string? JoinCode,
    DateTime? JoinCodeExpiresAt,
    Guid? AgentConfigurationId,
    DateTime CreatedAt,
    List<GroupMemberDto> Members);
