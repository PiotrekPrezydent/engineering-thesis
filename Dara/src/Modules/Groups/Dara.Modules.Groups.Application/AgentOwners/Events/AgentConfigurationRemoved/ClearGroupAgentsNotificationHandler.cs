using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.Groups.Commands.ClearGroupAgent;
using Dara.Modules.Groups.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentOwners.Events.AgentConfigurationRemoved;

// one transaction changes one aggregate, so every group that chose the configuration is cleared by its own command; such a
// group has no agent until its owner chooses another configuration
public class ClearGroupAgentsNotificationHandler : IDomainEventNotificationHandler<AgentConfigurationRemovedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IInternalCommandScheduler _commandScheduler;

    public ClearGroupAgentsNotificationHandler(IReadModel readModel, IInternalCommandScheduler commandScheduler)
    {
        _readModel = readModel;
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(AgentConfigurationRemovedNotification notification)
    {
        var configurationId = notification.DomainEvent.AgentConfigurationId;
        var groupIds = await _readModel.Query<Group>()
            .Where(g => g.AgentConfigurationId == configurationId)
            .Select(g => g.Id)
            .ToListAsync();

        foreach (var groupId in groupIds)
        {
            await _commandScheduler.EnqueueAsync(new ClearGroupAgentCommand(groupId.Value, configurationId.Value));
        }
    }
}
