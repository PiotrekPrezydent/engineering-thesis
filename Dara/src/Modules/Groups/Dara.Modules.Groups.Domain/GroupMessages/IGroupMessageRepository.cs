namespace Dara.Modules.Groups.Domain.GroupMessages;

public interface IGroupMessageRepository : IRepository
{
    Task AddAsync(GroupMessage groupMessage);

    // a repeated command finds the message it already recorded
    Task<bool> ExistsAsync(GroupMessageId groupMessageId);
}
