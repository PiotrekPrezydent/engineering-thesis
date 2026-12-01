using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Orchestration.Application.Presence;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.Groups;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Microsoft.Extensions.Logging;

namespace Dara.Server.Modules.Orchestration.Application.AgentRuns.StartAgentRun;

// only saves the run, the model is called later from the outbox
public class StartAgentRunCommandHandler : ICommandHandler<StartAgentRunCommand>
{
    private readonly IGroupRepository _groupRepository;
    private readonly IParticipantRepository _participantRepository;
    private readonly IAgentRunRepository _agentRunRepository;
    private readonly IParticipantPresence _presence;
    private readonly ILogger<StartAgentRunCommandHandler> _logger;

    public StartAgentRunCommandHandler(IGroupRepository groupRepository, IParticipantRepository participantRepository,
        IAgentRunRepository agentRunRepository, IParticipantPresence presence, ILogger<StartAgentRunCommandHandler> logger)
    {
        _groupRepository = groupRepository;
        _participantRepository = participantRepository;
        _agentRunRepository = agentRunRepository;
        _presence = presence;
        _logger = logger;
    }

    public async Task HandleAsync(StartAgentRunCommand command)
    {
        var group = await _groupRepository.GetByIdAsync(new GroupId(command.GroupId));

        // an ordinary message of the group
        var prompt = group.FindPrompt(command.Message);
        if (prompt is null)
            return;

        // revoked clients never take part; the author may be offline, but only devices online get steps
        var participants = (await _participantRepository.GetByIdsAsync(group.Participants)).Where(p => !p.IsRevoked).ToList();
        var tools = participants
            .Where(p => _presence.IsOnline(p.Id.Value))
            .SelectMany(p => p.ToToolSnapshots())
            .ToList();

        try
        {
            var agentRun = AgentRun.Start(group.ToSnapshot(), participants.Select(p => p.ToSnapshot()).ToList(), tools,
                new ParticipantId(command.AuthorId), command.MessageId, prompt);

            await _agentRunRepository.AddAsync(agentRun);
        }
        catch (BuisnessRuleValidationException exception)
        {
            // a broken rule does not change on a retry, so the command ends here
            _logger.LogWarning("agent run for message {MessageId} not started: {Reason}", command.MessageId, exception.BrokenRule.Message);
        }
    }
}
