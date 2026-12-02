using Dara.Server.BuildingBlocks.Application.Queries;

namespace Dara.Server.Modules.Groups.Application.Messages.GetGroupMessages;

// the newest Count messages of the group, the oldest first
public record GetGroupMessagesQuery(Guid GroupId, Guid MemberId, int Count = 50) : IQuery<List<GroupMessageDto>>;
