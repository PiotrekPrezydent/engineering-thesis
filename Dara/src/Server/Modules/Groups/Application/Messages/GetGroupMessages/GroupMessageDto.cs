namespace Dara.Server.Modules.Groups.Application.Messages.GetGroupMessages;

public record GroupMessageDto(Guid MessageId, Guid AuthorId, string AuthorName, string Content, DateTime SentAt);
