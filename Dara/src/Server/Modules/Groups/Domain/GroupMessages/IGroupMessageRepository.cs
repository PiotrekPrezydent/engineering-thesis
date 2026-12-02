using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Groups.Domain.Groups;

namespace Dara.Server.Modules.Groups.Domain.GroupMessages;

public interface IGroupMessageRepository : IRepository
{
    public Task AddAsync(GroupMessage groupMessage);
    
    public Task<GroupMessage> GetByIdAsync(GroupMessageId groupMessageId);

    // the newest messages of a group, the oldest of them first
    public Task<IReadOnlyList<GroupMessage>> GetLatestAsync(GroupId groupId, int count);
}