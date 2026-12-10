using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.Groups.Queries.GetGroupAgent;

// the name, provider and model of the chosen configuration; never the key, the endpoint or the system prompt
public class GetGroupAgentQueryHandler : IQueryHandler<GetGroupAgentQuery, GroupAgentDto?>
{
    private readonly IReadModel _readModel;

    public GetGroupAgentQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<GroupAgentDto?> HandleAsync(GetGroupAgentQuery query)
    {
        var groupId = new GroupId(query.GroupId);
        var group = await _readModel.Query<Group>().SingleOrDefaultAsync(g => g.Id == groupId && g.DeletedAt == null);
        if (group is null)
            return null;

        if (group.AgentConfigurationId is not { } configurationId)
            return new GroupAgentDto(group.Id.Value, null, null, null, null);

        var ownerUserId = await _readModel.Query<Member>()
            .Where(m => m.Id == group.OwnerId)
            .Select(m => m.UserId)
            .SingleOrDefaultAsync();
        var owner = ownerUserId is null
            ? null
            : await _readModel.Query<AgentOwner>()
                .Include(o => o.Configurations)
                .SingleOrDefaultAsync(o => o.Id == ownerUserId);

        // the configuration may be gone a moment before its group is cleared
        var configuration = owner?.FindConfiguration(configurationId);
        return configuration is null
            ? new GroupAgentDto(group.Id.Value, null, null, null, null)
            : new GroupAgentDto(group.Id.Value, configuration.Id.Value, configuration.Name, configuration.ProviderName, configuration.ModelName);
    }
}
