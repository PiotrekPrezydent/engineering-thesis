using Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;

namespace Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;

// no next cursor on the last page
public record GroupMessagesPage(List<GroupMessageDto> Items, string? NextCursor);
