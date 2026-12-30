namespace Dara.Modules.Groups.Domain.GroupMessages.Contents;

// a message of a member, a prompt in the agent channel or an answer of the agent without tools
public sealed record TextContent(string Text) : MessageContent;
