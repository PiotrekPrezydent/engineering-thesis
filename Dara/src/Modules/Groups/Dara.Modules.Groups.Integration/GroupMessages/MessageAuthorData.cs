namespace Dara.Modules.Groups.Integration.GroupMessages;

// Kind is Member, Agent or Server; MemberId only for a member; the name of a member, of the model or of the server
public record MessageAuthorData(string Kind, Guid? MemberId, string Name);
