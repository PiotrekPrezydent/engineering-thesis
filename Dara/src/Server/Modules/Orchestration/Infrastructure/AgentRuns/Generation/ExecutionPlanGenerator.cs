using Dara.Server.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns.Generation;

// one prompt to the function invocation loop of microsoft.extensions.ai over the provider client, tools only record calls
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
        var settings = request.Settings;
        var provider = _providers.FirstOrDefault(p => string.Equals(p.ProviderName, settings.ProviderName, StringComparison.OrdinalIgnoreCase));
        if (provider is null)
            return Failed($"unknown chat client provider '{settings.ProviderName}'");

        if (provider.RequiresCredentials && string.IsNullOrWhiteSpace(request.ApiKey))
            return Failed("the group has no api key");

        if (provider.RequiresCredentials && string.IsNullOrWhiteSpace(settings.ModelName))
            return Failed("the group has no model name");

        if (request.Tools.Count == 0)
            return Failed("no participant of the group has tools");

        // aliases are built on the fly and every function keeps its own tool id, so nothing is stored
        var calls = new List<ToolCall>();
        var aliases = ToolAliasBuilder.Build(request.Tools);
        var options = new ChatOptions
        {
            ToolMode = ChatToolMode.Auto,
            Tools = request.Tools.Select(t => (AITool)new PlanningToolFunction(t, aliases[t.ToolId], request.Tools, calls)).ToList()
        };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        try
        {
            // calls run one by one in the order of the answer, so the order of the list is the numbering the model sees
            using var client = provider.Create(request.ApiKey, settings.ModelName, settings.Endpoint)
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

    // results of the last round tell whether the model left a call with an error
    private static PlanGenerationResult Evaluate(ChatResponse response, List<ToolCall> calls)
    {
        var lastRound = response.Messages
            .Select(m => m.Contents.OfType<FunctionResultContent>().Select(r => r.Result?.ToString() ?? "").ToList())
            .LastOrDefault(results => results.Count > 0);

        var error = lastRound?.FirstOrDefault(r => !r.StartsWith(PlanningToolFunction.ResultPrefix, StringComparison.Ordinal));
        if (error is not null)
            return Failed($"the model left a call with an error: {Shorten(error)}");

        if (calls.Count == 0)
            return Failed($"the model proposed no calls: {Shorten(response.Text)}");

        return new PlanGenerated(calls.ToList());
    }

    private static PlanGenerationFailed Failed(string reason)
    {
        return new PlanGenerationFailed(reason);
    }

    private static string Shorten(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= MaxAnswerLength ? trimmed : trimmed[..MaxAnswerLength] + "...";
    }

    private static string Redact(string text, string apiKey)
    {
        return string.IsNullOrEmpty(apiKey) ? text : text.Replace(apiKey, "***", StringComparison.Ordinal);
    }
}
