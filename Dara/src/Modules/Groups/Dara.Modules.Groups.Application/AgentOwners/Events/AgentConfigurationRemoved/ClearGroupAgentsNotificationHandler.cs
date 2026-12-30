using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Groups.Application.Groups.InternalCommands.ClearGroupAgent;
using Dara.Modules.Groups.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentOwners.Events.AgentConfigurationRemoved;

// a command for each group, so one that fails is repeated without the others
internal class ClearGroupAgentsNotificationHandler : IDomainEventNotificationHandler<AgentConfigurationRemovedNotification>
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
