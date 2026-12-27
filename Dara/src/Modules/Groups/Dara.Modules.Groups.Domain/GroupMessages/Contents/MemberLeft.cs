using Dara.Modules.Groups.Domain.Members;

namespace Dara.Modules.Groups.Domain.GroupMessages.Contents;

public sealed record MemberLeft(MemberId MemberId) : MessageContent;
