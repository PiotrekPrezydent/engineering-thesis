using Dara.Modules.Groups.Domain.GroupMessages.Authors;

namespace Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;

// Kind is Member, Agent or Server; MemberId only for a member
public record MessageAuthorDto(string Kind, Guid? MemberId, string Name)
{
    public const string ServerName = "Server";

    // the name of a member comes from its projection, the agent is named by its model
    internal static MessageAuthorDto From(MessageAuthor author, string? memberName)
    {
        return author switch
        {
            MemberAuthor member => new MessageAuthorDto("Member", member.MemberId.Value, memberName ?? ""),
            AgentAuthor agent => new MessageAuthorDto("Agent", null, agent.ModelName),
            ServerAuthor => new MessageAuthorDto("Server", null, ServerName),
            _ => throw new ArgumentOutOfRangeException(nameof(author), author.GetType().Name, "unknown author")
        };
    }
}
