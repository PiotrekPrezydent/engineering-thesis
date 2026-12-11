using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Http;
using Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;
using Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;
using Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;

namespace Dara.Api.Modules.Groups.Mapping;

// the kinds of the module are the texts of MessageChannels, MessageAuthorKinds and MessageContentKinds
public static class MessageResponses
{
    public static ListResponse<GroupMessageResponse> ToResponse(this GroupMessagesPage page)
    {
        return new ListResponse<GroupMessageResponse>(page.Items.Select(m => m.ToResponse()).ToList(), page.NextCursor);
    }

    public static GroupMessageResponse ToResponse(this GroupMessageDto message)
    {
        return new GroupMessageResponse(
            message.MessageId,
            message.Channel,
            message.Author.ToResponse(),
            message.Content.ToResponse(),
            message.SentAt,
            message.AgentRunId);
    }

    public static MessageAuthorResponse ToResponse(this MessageAuthorDto author)
    {
        return new MessageAuthorResponse(author.Kind, author.MemberId, author.Name);
    }

    public static MessageContentResponse ToResponse(this MessageContentDto content)
    {
        return new MessageContentResponse(content.Kind, content.Text, content.MemberId, content.AgentRunId, content.ToolCallId);
    }

    public static SendGroupMessageResponse ToResponse(this SendGroupMessageResult result)
    {
        return new SendGroupMessageResponse(result.MessageId, result.AgentRunId);
    }
}
