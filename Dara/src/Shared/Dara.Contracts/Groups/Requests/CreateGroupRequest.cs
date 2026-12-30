namespace Dara.Contracts.Groups.Requests;

// the caller becomes the owner and the first member
public record CreateGroupRequest(string Name);
