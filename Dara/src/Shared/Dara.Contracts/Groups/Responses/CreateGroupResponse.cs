namespace Dara.Contracts.Groups.Responses;

// the first join code does not expire
public record CreateGroupResponse(Guid GroupId, string JoinCode);
