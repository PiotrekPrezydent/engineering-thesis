using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// one prompt to the function invocation loop of microsoft.extensions.ai over the provider client, tools only record calls;
// no calls is a text answer, results of devices never go to the model
internal sealed class ExecutionPlanGenerator : IExecutionPlanGenerator
{
    private const int MaxAnswerLength = 300;

    private readonly IReadOnlyList<IChatClientProvider> _providers;
    private readonly ExecutionPlanGeneratorOptions _options;
    private readonly ILogger<ExecutionPlanGenerator> _logger;

    public ExecutionPlanGenerator(IEnumerable<IChatClientProvider> providers, ExecutionPlanGeneratorOptions options,
        ILogger<ExecutionPlanGenerator> logger)
    {
        _providers = providers.ToList();
        _options = options;
        _logger = logger;
    }

    public async Task<PlanGenerationResult> GenerateAsync(PlanGenerationRequest request, CancellationToken cancellationToken)
    {
        var configuration = request.Configuration;

        // names of providers come from people, so letter case does not matter
        var provider = _providers.FirstOrDefault(p => string.Equals(p.ProviderName, configuration.ProviderName, StringComparison.OrdinalIgnoreCase));
        if (provider is null)
            return Failed($"unknown model provider '{configuration.ProviderName}'");

        if (provider.RequiresCredentials && string.IsNullOrWhiteSpace(request.ApiKey))
            return Failed("the agent configuration has no api key");

        if (provider.RequiresCredentials && string.IsNullOrWhiteSpace(configuration.ModelName))
            return Failed("the agent configuration has no model name");

        // aliases are built on the fly and every function keeps its own tool id, so nothing is stored; without tools the model
        // can only answer with text
        var calls = new List<ToolCall>();
        var tools = request.Group.GetTools();
        var aliases = ToolAliasBuilder.Build(request.Group);
        var options = new ChatOptions();
        if (tools.Count > 0)
        {
            options.ToolMode = ChatToolMode.Auto;
            options.Tools = tools
                .Select(t => (AITool)new PlanningToolFunction(t, request.Group.GetExecutor(t.ToolId), aliases[t.ToolId], tools, calls))
                .ToList();
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        try
        {
            // calls run one by one in the order of the answer, so the order of the list is the numbering the model sees
            using var client = provider.Create(request.ApiKey, configuration.ModelName, configuration.Endpoint)
                .AsBuilder()
                .UseFunctionInvocation(configure: loop =>
                {
                    loop.MaximumIterationsPerRequest = _options.MaximumIterations;
                    loop.AllowConcurrentInvocation = false;
                })
                .Build();

            var response = await client.GetResponseAsync(PlanningPrompt.CreateMessages(request, aliases), options, timeout.Token);

            return Evaluate(response, calls);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return Failed($"the model did not finish the plan within {_options.TimeoutSeconds} s");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // the provider message can repeat the request, so the key is cut out of it
            var reason = Redact($"the model provider failed: {exception.Message}", request.ApiKey);
            _logger.LogWarning("plan generation failed: {Reason}", reason);
            return Failed(reason);
        }
    }

    // results of the last round tell whether the model left a call with an error; the loop sums the tokens of every round
    private static PlanGenerationResult Evaluate(ChatResponse response, List<ToolCall> calls)
    {
        var usage = new TokenUsage(response.Usage?.InputTokenCount ?? 0, response.Usage?.OutputTokenCount ?? 0);

        var lastRound = response.Messages
            .Select(m => m.Contents.OfType<FunctionResultContent>().Select(r => r.Result?.ToString() ?? "").ToList())
            .LastOrDefault(results => results.Count > 0);

        var error = lastRound?.FirstOrDefault(r => !r.StartsWith(PlanningToolFunction.ResultPrefix, StringComparison.Ordinal));
        if (error is not null)
            return new PlanGenerationFailed($"the model left a call with an error: {Shorten(error)}", usage);

        // the handler decides about an empty text
        if (calls.Count == 0)
            return new TextAnswered(response.Text, usage);

        return new PlanGenerated(calls.ToList(), usage);
    }

    private static PlanGenerationFailed Failed(string reason)
    {
        return new PlanGenerationFailed(reason, Usage: null);
    }

    private static string Shorten(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= MaxAnswerLength ? trimmed : trimmed[..MaxAnswerLength] + "...";
    }

    private static string Redact(string text, string? apiKey)
    {
        return string.IsNullOrEmpty(apiKey) ? text : text.Replace(apiKey, "***", StringComparison.Ordinal);
    }
}
