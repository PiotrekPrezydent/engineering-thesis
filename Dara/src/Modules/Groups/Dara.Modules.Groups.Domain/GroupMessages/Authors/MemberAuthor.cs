using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.GroupMessages.Authors;

// a person with a text or a prompt, who joined, or the device that ended a tool call
public sealed record MemberAuthor(MemberId MemberId) : MessageAuthor;
