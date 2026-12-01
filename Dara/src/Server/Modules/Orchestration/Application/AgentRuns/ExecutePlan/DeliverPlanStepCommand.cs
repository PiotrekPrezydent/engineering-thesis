using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.ExecutePlan;

public record DeliverPlanStepCommand(PlanStepDelivery Delivery) : ICommand;

// sends only a step still saved as sent, so a retry after a result came first does not send it again;
// the run is read again after the answer of the client, which may take seconds
public class DeliverPlanStepCommandHandler : ICommandHandler<DeliverPlanStepCommand>
{
    private readonly IReadModel _readModel;
    private readonly IAgentRunRepository _repository;
    private readonly IPlanStepDispatcher _dispatcher;

    public DeliverPlanStepCommandHandler(IReadModel readModel, IAgentRunRepository repository, IPlanStepDispatcher dispatcher)
    {
        _readModel = readModel;
        _repository = repository;
        _dispatcher = dispatcher;
    }

    public async Task HandleAsync(DeliverPlanStepCommand command)
    {
        var delivery = command.Delivery;
        if (!await IsStillSentAsync(delivery))
            return;

        var result = await _dispatcher.DispatchAsync(delivery, CancellationToken.None);

        var agentRun = await _repository.GetByIdAsync(new AgentRunId(delivery.AgentRunId));
        var stepId = new PlanStepId(delivery.StepId);
        var clientId = new ParticipantId(delivery.ClientId);

        // a result or a disconnect may have ended the step meanwhile; then the answer changes nothing
        if (!agentRun.FindStep(stepId).IsInProgress)
            return;

        switch (result)
        {
            case PlanStepAccepted:
                agentRun.AcknowledgeStep(stepId, clientId);
                break;

            case PlanStepRejected rejected:
                agentRun.FailStep(stepId, clientId, $"the client rejected the step: {rejected.Reason}");
                break;

            case PlanStepNotDelivered:
                agentRun.TimeOutStep(stepId);
                break;
        }
    }

    private async Task<bool> IsStillSentAsync(PlanStepDelivery delivery)
    {
        var agentRun = await _readModel.Query<AgentRun>()
            .Include(r => r.Plan)
            .ThenInclude(p => p!.Steps)
            .FirstOrDefaultAsync(r => r.Id.Match(delivery.AgentRunId));

        return agentRun?.Plan?.Steps.Any(s => s.Id.Value == delivery.StepId && s.Status == PlanStepStatus.Sent) == true;
    }
}
