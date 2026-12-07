namespace Dara.Api.Modules.Contracts;

// requests of the groups endpoints

public sealed record ListGroupsRequest(bool? OwnedOnly);

public sealed record CreateGroupRequest(string Name);

public sealed record GetGroupRequest(Guid GroupId);

public sealed record DeleteGroupRequest(Guid GroupId);

public sealed record JoinGroupRequest(string JoinCode);

public sealed record LeaveGroupRequest(Guid GroupId);

public sealed record ListGroupMessagesRequest(Guid GroupId, DateTime? Before, int? Take);

public sealed record PostGroupMessageRequest(string Message);
