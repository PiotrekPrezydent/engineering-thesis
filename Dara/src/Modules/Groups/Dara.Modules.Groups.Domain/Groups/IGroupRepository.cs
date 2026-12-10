namespace Dara.Modules.Groups.Domain.Groups;

public interface IGroupRepository : IRepository
{
    Task AddAsync(Group group);

    // a deleted group looks like one that does not exist
    Task<Group> GetByIdAsync(GroupId groupId);
}
