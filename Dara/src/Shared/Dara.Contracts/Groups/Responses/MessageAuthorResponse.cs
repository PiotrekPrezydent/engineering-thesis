namespace Dara.Contracts.Groups.Responses;

// Kind is one of MessageAuthorKinds, MemberId only for a member
public record MessageAuthorResponse(string Kind, Guid? MemberId, string Name);
