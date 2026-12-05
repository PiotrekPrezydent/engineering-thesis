namespace Dara.Contracts.Groups;

// for now a group is owned by a client: a hub client of the signed-in account becomes its owner
public record CreateGroupRequest(string Name, Guid ClientId);
