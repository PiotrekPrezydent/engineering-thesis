using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.Groups;

public interface IGroupRepository : IRepository
{
    public Task AddAsync(Group group);

    public Task<Group> GetByIdAsync(GroupId groupId);

    public Task<Group?> FindByIdAsync(GroupId groupId);

    // the key is read only when the model is called, it never goes into a snapshot or an event
    public Task<string> GetApiKeyAsync(GroupId groupId);
}
