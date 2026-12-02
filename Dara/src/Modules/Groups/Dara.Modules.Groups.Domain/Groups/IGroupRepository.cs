using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Groups.Domain.Groups;

public interface IGroupRepository : IRepository
{
    Task AddAsync(Group group);
    
    Task<Group> GetByIdAsync(GroupId groupId);
}