using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Identity.Integration;
using Dara.Modules.Orchestration.Domain.AgentRuns;
using Dara.Modules.Orchestration.Domain.Participants;

namespace Dara.Modules.Orchestration.Application.AgentRuns.TimeOutClientSteps;

// the last connection of the client closed, so a step it runs will never answer
public class ClientDisconnectedIntegrationEventHandler : IIntegrationEventHandler<ClientDisconnectedIntegrationEvent>
{
    private readonly IInternalCommandScheduler _commandScheduler;

    public ClientDisconnectedIntegrationEventHandler(IInternalCommandScheduler commandScheduler)
    {
        _commandScheduler = commandScheduler;
    }

    public async Task HandleAsync(ClientDisconnectedIntegrationEvent integrationEvent)
    {
        await _commandScheduler.EnqueueAsync(new TimeOutClientStepsCommand(integrationEvent.ClientId));
    }
}

public record TimeOutClientStepsCommand(Guid ClientId) : IOrderedInternalCommand
{
    // queued commands of one participant run in order
    [JsonIgnore]
    public string OrderingKey => $"participant:{ClientId}";
}

public class TimeOutClientStepsCommandHandler : ICommandHandler<TimeOutClientStepsCommand>
{
    private readonly IAgentRunRepository _repository;

    public TimeOutClientStepsCommandHandler(IAgentRunRepository repository)
    {
        _repository = repository;
    }

    public async Task HandleAsync(TimeOutClientStepsCommand command)
    {
        var clientId = new ParticipantId(command.ClientId);

        foreach (var agentRun in await _repository.GetWithStepInProgressOfAsync(clientId))
        {
            if (agentRun.FindStepInProgressOf(clientId) is { } step)
                agentRun.TimeOutStep(step.Id);
        }
    }
}
