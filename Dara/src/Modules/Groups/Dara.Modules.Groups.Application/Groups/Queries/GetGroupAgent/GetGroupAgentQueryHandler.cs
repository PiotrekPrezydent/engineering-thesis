using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.Groups.Queries.GetGroupAgent;

// the name, provider and model of the chosen configuration; never the key, the endpoint or the system prompt
internal class GetGroupAgentQueryHandler : IQueryHandler<GetGroupAgentQuery, GroupAgentDto?>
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

        var configuration = await _readModel.Query<Member>()
            .Where(m => m.Id == group.OwnerId)
            .Join(_readModel.Query<AgentOwner>(), m => m.UserId, o => o.Id, (_, o) => o)
            .SelectMany(o => o.Configurations)
            .Where(c => c.Id == configurationId)
            .Select(c => new { c.Id, c.Name, c.ProviderName, c.ModelName })
            .SingleOrDefaultAsync();

        // the configuration may be gone a moment before its group is cleared
        return configuration is null
            ? new GroupAgentDto(group.Id.Value, null, null, null, null)
            : new GroupAgentDto(group.Id.Value, configuration.Id.Value, configuration.Name, configuration.ProviderName, configuration.ModelName);
    }
}
