using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Domain.GroupMessages;

namespace Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;

// get_group_messages guards the reading; the newest first, one channel or both, the cursor is the next cursor of the page before
public record GetGroupMessagesQuery(Guid GroupId, MessageChannel? Channel, string? Cursor, int Limit = 50) : IQuery<GroupMessagesPage>;
