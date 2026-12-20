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

// no transaction is open while the model answers, the run changes once after it; the author may cancel in the meantime, then the
// save of this run fails on its row version and the retry finds the run no longer generating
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
        var agentRun = await _agentRuns.GetByIdAsync(new AgentRunId(command.AgentRunId));

        // a repeated command does not call the model again
        if (!agentRun.IsGeneratingPlan())
            return;

        // the run keeps only the id of the key, a key removed since the start ends the run
        var configuration = agentRun.Configuration;
        string? apiKey = null;
        if (configuration.ApiKeyId is { } apiKeyId)
        {
            var agentOwner = await _agentOwners.FindByIdAsync(configuration.AgentOwnerId);
            if (agentOwner?.FindApiKey(apiKeyId) is not { } key)
            {
                agentRun.FailPlanGeneration("the api key of the agent configuration was removed", usage: null);
                return;
            }

            // a key encrypted with another server key never becomes readable, a retry would not help
            try
            {
                apiKey = _apiKeyProtector.Unprotect(key.EncryptedKey);
            }
            catch (CryptographicException)
            {
                agentRun.FailPlanGeneration("the api key cannot be read, enter it again", usage: null);
                return;
            }
        }

        var request = new PlanGenerationRequest(await ReadPromptAsync(agentRun.MessageId), agentRun.AuthorName, configuration, apiKey,
            agentRun.Group);

        // the generator has its own time limit
        var result = await _generator.GenerateAsync(request, CancellationToken.None);

        // the object in memory does not see a cancel saved during the call, the row version does
        if (!agentRun.IsGeneratingPlan())
            return;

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
