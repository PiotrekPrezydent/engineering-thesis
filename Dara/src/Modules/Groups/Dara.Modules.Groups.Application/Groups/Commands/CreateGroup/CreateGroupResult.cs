namespace Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;

// the first join code does not expire
public record CreateGroupResult(Guid GroupId, string JoinCode);
