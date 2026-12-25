using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.GenerateExecutionPlan;

// no transaction is open while the model answers, the run changes once after it. The run is read again after the answer, so a
// cancel in the meantime is seen; one between that read and the save fails the save on the row version, and the retry finds the
// run no longer generating
public class GenerateExecutionPlanCommandHandler : ICommandHandler<GenerateExecutionPlanCommand>
{
    private readonly IAgentRunRepository _agentRuns;
    private readonly IAgentOwnerRepository _agentOwners;
    private readonly IReadModel _readModel;
    private readonly IApiKeyProtector _apiKeyProtector;
    private readonly IExecutionPlanGenerator _generator;

    public GenerateExecutionPlanCommandHandler(IAgentRunRepository agentRuns, IAgentOwnerRepository agentOwners, IReadModel readModel,
        IApiKeyProtector apiKeyProtector, IExecutionPlanGenerator generator)
    {
        _agentRuns = agentRuns;
        _agentOwners = agentOwners;
        _readModel = readModel;
        _apiKeyProtector = apiKeyProtector;
        _generator = generator;
    }

    public async Task HandleAsync(GenerateExecutionPlanCommand command)
    {
        var id = new AgentRunId(command.AgentRunId);

        // without tracking: a run tracked before the call would hide what was saved during it
        var asked = await _readModel.Query<AgentRun>().SingleOrDefaultAsync(r => r.Id == id) ?? throw new EntityNotFoundException("AgentRun", id);

        // a repeated command does not call the model again
        if (!asked.IsGeneratingPlan())
            return;

        var result = await GenerateAsync(asked);

        var agentRun = await _agentRuns.GetByIdAsync(id);
        if (!agentRun.IsGeneratingPlan())
        {
            agentRun.RecordUsage(result.Usage);
            return;
        }

        switch (result)
        {
            case PlanGenerated generated:
                CreatePlan(agentRun, generated);
                break;

            // a model that answers with nothing failed, an empty message would say nothing to the author
            case TextAnswered answered when string.IsNullOrWhiteSpace(answered.Text):
                agentRun.FailPlanGeneration("the model answered with no text", answered.Usage);
                break;

            case TextAnswered answered:
                agentRun.Answer(answered.Text.Trim(), answered.Usage);
                break;

            case PlanGenerationFailed failed:
                agentRun.FailPlanGeneration(failed.Reason, failed.Usage);
                break;
        }
    }

    private async Task<PlanGenerationResult> GenerateAsync(AgentRun agentRun)
    {
        // the run keeps only the id of the key, a key removed since the start ends the run
        var configuration = agentRun.Configuration;
        string? apiKey = null;
        if (configuration.ApiKeyId is { } apiKeyId)
        {
            var agentOwner = await _agentOwners.FindByIdAsync(configuration.AgentOwnerId);
            if (agentOwner?.FindApiKey(apiKeyId) is not { } key)
                return new PlanGenerationFailed("the api key of the agent configuration was removed", TokenUsage.None);

            // a key encrypted with another server key never becomes readable, a retry would not help
            try
            {
                apiKey = _apiKeyProtector.Unprotect(key.EncryptedKey);
            }
            catch (CryptographicException)
            {
                return new PlanGenerationFailed("the api key cannot be read, enter it again", TokenUsage.None);
            }
        }

        var request = new PlanGenerationRequest(await ReadPromptAsync(agentRun.MessageId), agentRun.AuthorName, configuration, apiKey,
            agentRun.Group);

        // the generator has its own time limit
        return await _generator.GenerateAsync(request, CancellationToken.None);
    }

    // the prompt is the text of the member in the agent channel, the message never changes
    private async Task<string> ReadPromptAsync(GroupMessageId messageId)
    {
        var content = await _readModel.Query<GroupMessage>().Where(m => m.Id == messageId).Select(m => m.Content).SingleAsync();
        return content is TextContent text ? text.Text : string.Empty;
    }

    // the generator checks calls with the same rules; a broken rule here ends the run instead of calling the model again
    private static void CreatePlan(AgentRun agentRun, PlanGenerated generated)
    {
        try
        {
            agentRun.CreatePlan(generated.Calls, generated.Usage, generated.AnswerTemplate);
        }
        catch (BusinessRuleValidationException exception)
        {
            agentRun.FailPlanGeneration($"the plan broke a rule: {exception.BrokenRule.Message}", generated.Usage);
        }
    }
}
