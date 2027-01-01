using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Secrets;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Application.Groups;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.GenerateExecutionPlan;

// the run is read again after the model answers, because it may be cancelled in the meantime; the cancel and the stop of the server
// interrupt the model
internal class GenerateExecutionPlanCommandHandler : ICommandHandler<GenerateExecutionPlanCommand>
{
    private readonly IAgentRunRepository _agentRuns;
    private readonly IAgentOwnerRepository _agentOwners;
    private readonly IReadModel _readModel;
    private readonly ISecretProtector _protector;
    private readonly IExecutionPlanGenerator _generator;
    private readonly RunningPlanGenerations _generations;
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly ICommandCancellation _cancellation;
    private readonly TimeProvider _timeProvider;

    public GenerateExecutionPlanCommandHandler(IAgentRunRepository agentRuns, IAgentOwnerRepository agentOwners, IReadModel readModel,
        ISecretProtector protector, IExecutionPlanGenerator generator, RunningPlanGenerations generations,
        IInternalCommandScheduler commandScheduler, ICommandCancellation cancellation, TimeProvider timeProvider)
    {
        _agentRuns = agentRuns;
        _agentOwners = agentOwners;
        _readModel = readModel;
        _protector = protector;
        _generator = generator;
        _generations = generations;
        _commandScheduler = commandScheduler;
        _cancellation = cancellation;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(GenerateExecutionPlanCommand command)
    {
        var id = new AgentRunId(command.AgentRunId);
        using var generation = _generations.Start(id, _cancellation.Token);

        // without tracking: a run tracked before the call would hide what was saved during it
        var asked = await _readModel.Query<AgentRun>().SingleOrDefaultAsync(r => r.Id == id) ?? throw new EntityNotFoundException("AgentRun", id);

        // a repeated command does not call the model again
        if (!asked.IsGeneratingPlan())
            return;

        // a run saved at the moment its group was deleted is not among the runs the deletion stops
        if (await _readModel.FindActiveMemberIdsAsync(asked.GroupId) is null)
        {
            (await _agentRuns.GetByIdAsync(id)).AbortWithoutMembers(null, _timeProvider.GetUtcNow().UtcDateTime);
            return;
        }

        var result = await GenerateAsync(asked, generation.Token);

        var agentRun = await _agentRuns.GetByIdAsync(id);
        if (!agentRun.IsGeneratingPlan())
        {
            agentRun.RecordUsage(result.Usage);
            return;
        }

        // after the answer of the model, which may take minutes
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        switch (result)
        {
            case PlanGenerated generated:
                CreatePlan(agentRun, generated, now);
                // a device removed or a group deleted while the model was answering
                agentRun.AbortWithoutMembers(await _readModel.FindActiveMemberIdsAsync(agentRun.GroupId), now);
                break;

            // a model that answers with nothing failed, an empty message would say nothing to the author
            case TextAnswered answered when string.IsNullOrWhiteSpace(answered.Text):
                agentRun.FailPlanGeneration("the model answered with no text", answered.Usage, now);
                break;

            case TextAnswered answered:
                agentRun.Answer(answered.Text.Trim(), answered.Usage, now);
                break;

            case PlanGenerationFailed failed:
                agentRun.FailPlanGeneration(failed.Reason, failed.Usage, now);
                break;

            // the run still needs its plan, so the server stops: the answers so far are paid for, a new command asks again after the start
            case PlanGenerationCancelled cancelled:
                agentRun.RecordUsage(cancelled.Usage);
                await _commandScheduler.EnqueueAsync(new GenerateExecutionPlanCommand(command.AgentRunId, asked.Configuration.AgentOwnerId.Value));
                break;
        }
    }

    private async Task<PlanGenerationResult> GenerateAsync(AgentRun agentRun, CancellationToken cancellationToken)
    {
        // the run keeps only the id of the key, a key removed since the start ends the run
        var configuration = agentRun.Configuration;
        string? apiKey = null;
        if (configuration.ApiKeyId is { } apiKeyId)
        {
            var agentOwner = await _agentOwners.FindByIdAsync(configuration.AgentOwnerId);
            if (agentOwner?.FindApiKey(apiKeyId) is not { } key)
                return new PlanGenerationFailed("the api key of the agent configuration was removed", TokenUsage.None);

            // a key of another server key or of another account never becomes readable, a retry would not help
            try
            {
                apiKey = _protector.UnprotectApiKey(agentOwner.Id, key.Id, key.EncryptedKey);
            }
            catch (CryptographicException)
            {
                return new PlanGenerationFailed("the api key cannot be read, enter it again", TokenUsage.None);
            }
        }

        var sentAt = TimeZoneInfo.ConvertTime(new DateTimeOffset(agentRun.StartedAt, TimeSpan.Zero), _timeProvider.LocalTimeZone);
        var request = new PlanGenerationRequest(agentRun.Id, await ReadPromptAsync(agentRun.MessageId), sentAt, agentRun.AuthorName,
            configuration, apiKey, agentRun.Group);

        // the generator has its own time limit
        return await _generator.GenerateAsync(request, cancellationToken);
    }

    // the prompt is the text of the member in the agent channel, the message never changes
    private async Task<string> ReadPromptAsync(GroupMessageId messageId)
    {
        var content = await _readModel.Query<GroupMessage>().Where(m => m.Id == messageId).Select(m => m.Content).SingleAsync();
        return content is TextContent text ? text.Text : string.Empty;
    }

    // the generator checks calls with the same rules; a broken rule here ends the run instead of calling the model again
    private static void CreatePlan(AgentRun agentRun, PlanGenerated generated, DateTime now)
    {
        try
        {
            agentRun.CreatePlan(generated.Calls, generated.Usage, now, generated.AnswerTemplate);
        }
        catch (BusinessRuleValidationException exception)
        {
            agentRun.FailPlanGeneration($"the plan broke a rule: {exception.BrokenRule.Message}", generated.Usage, now);
        }
    }
}
