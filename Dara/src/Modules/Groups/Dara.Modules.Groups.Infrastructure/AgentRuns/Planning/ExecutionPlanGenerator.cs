using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;

// the planner of a rewoo run: the model gives every call of the plan in one response and the server answers each call with
// {{result:N}} instead of running it; a response is accepted as a whole or not at all, and the text after the plan is the answer
// template the server fills after the last step. No calls is a text answer, results of devices never go to the model
internal sealed class ExecutionPlanGenerator : IExecutionPlanGenerator
{
    private const int MaxAnswerLength = 300;

    private const string RejectedWithOthers =
        ErrorPrefix + "not accepted because another call of this response has errors; send all calls of the response again";

    private const string ErrorPrefix = PlanningToolFunction.ErrorPrefix;

    private readonly IReadOnlyList<IChatClientProvider> _providers;
    private readonly ExecutionPlanGeneratorOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ExecutionPlanGenerator> _logger;

    public ExecutionPlanGenerator(IEnumerable<IChatClientProvider> providers, ExecutionPlanGeneratorOptions options,
        TimeProvider timeProvider, ILogger<ExecutionPlanGenerator> logger)
    {
        _providers = providers.ToList();
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<PlanGenerationResult> GenerateAsync(PlanGenerationRequest request, CancellationToken cancellationToken)
    {
        var configuration = request.Configuration;

        // names of providers come from people, so letter case does not matter
        var provider = _providers.FirstOrDefault(p => string.Equals(p.ProviderName, configuration.ProviderName, StringComparison.OrdinalIgnoreCase));
        if (provider is null)
            return Failed($"unknown model provider '{configuration.ProviderName}'");

        // a configuration saved by an earlier version may miss them
        if (string.IsNullOrWhiteSpace(request.ApiKey) && provider.NeedsApiKey(configuration.Endpoint is not null))
            return Failed("the agent configuration has no api key");

        if (string.IsNullOrWhiteSpace(configuration.ModelName))
            return Failed("the agent configuration has no model name");

        // aliases are built on the fly and every function keeps its own tool id, so nothing is stored
        var tools = request.Group.GetTools();
        var functions = new Dictionary<string, PlanningToolFunction>();
        IReadOnlyDictionary<ToolId, string> aliases;
        string? described = null;
        try
        {
            aliases = ToolAliasBuilder.Build(request.Group);
            foreach (var tool in tools)
            {
                var executor = request.Group.GetExecutor(tool.ToolId);
                described = $"{tool.ToolId.MethodKey} of {executor.Name}";
                functions.Add(aliases[tool.ToolId], new PlanningToolFunction(tool, executor, aliases[tool.ToolId]));
            }
        }
        catch (Exception exception)
        {
            // the tools are frozen in the run, so another try would end the same way
            _logger.LogWarning(exception, "Tool {Tool} cannot be described to the model", described);
            return Failed(described is null
                ? "the tools of the group cannot be described to the model"
                : $"the tool {described} cannot be described to the model");
        }

        // without tools the model can only answer with text
        var options = new ChatOptions();
        if (functions.Count > 0)
        {
            options.ToolMode = ChatToolMode.Auto;
            options.AllowMultipleToolCalls = true;
            options.Tools = functions.Values.Cast<AITool>().ToList();
        }

        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(_options.TimeoutSeconds), _timeProvider);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        var usage = new UsageMeter();
        try
        {
            using var client = OfProvider(() => provider.Create(request.ApiKey, configuration.ModelName, configuration.Endpoint));
            return await PlanAsync(client, PlanningPrompt.CreateMessages(request, aliases), options, tools, functions, usage, timeout.Token);
        }
        // whatever a provider throws then, the reason is the cancel
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            return new PlanGenerationCancelled(usage.Total);
        }
        catch (Exception) when (timeout.IsCancellationRequested)
        {
            return Failed($"the model did not finish the plan within {_options.TimeoutSeconds} s", usage.Total);
        }
        catch (ModelProviderException failure)
        {
            var reason = ProviderFailureReason.Of(failure.Cause);
            _logger.LogWarning("Planning of run {AgentRunId} failed: {Reason} ({Failure})", request.AgentRunId.Value, reason,
                ProviderFailureReason.Describe(failure.Cause));
            return Failed(reason, usage.Total);
        }
        // a bug of this server: asking the model again would end the same way and cost the account another plan
        catch (Exception exception)
        {
            _logger.LogError(exception, "Planning of run {AgentRunId} failed in the server", request.AgentRunId.Value);
            return Failed("the server failed to plan the run", usage.Total);
        }
        finally
        {
            _logger.LogInformation("Planning of run {AgentRunId} took {Responses} response(s) of the model, {RejectedCalls} call(s) sent back",
                request.AgentRunId.Value, usage.Responses, usage.RejectedCalls);
        }
    }

    // one response of the model per iteration; the calls of a response are numbered after the calls accepted before it
    private async Task<PlanGenerationResult> PlanAsync(IChatClient client, List<ChatMessage> messages, ChatOptions options,
        IReadOnlyList<RunTool> tools, IReadOnlyDictionary<string, PlanningToolFunction> functions, UsageMeter usage,
        CancellationToken cancellationToken)
    {
        var calls = new List<ToolCall>();
        string? lastError = null;

        for (var iteration = 0; iteration < _options.MaximumIterations; iteration++)
        {
            var response = await OfProviderAsync(() => client.GetResponseAsync(messages, options, cancellationToken));
            usage.Add(response);
            GiveMissingCallIds(response, iteration);

            var requested = response.Messages.SelectMany(m => m.Contents.OfType<FunctionCallContent>()).ToList();
            if (requested.Count == 0)
            {
                // a model that gives up on an error does not get a plan without the call it could not fix
                if (lastError is not null)
                    return new PlanGenerationFailed($"the model left a call with an error: {Shorten(lastError)}", usage.Total);

                // a part of an answer is not an answer, and a plan stays good without its template
                var whyCut = WhyCut(response.FinishReason);
                if (calls.Count > 0)
                    return new PlanGenerated(calls.ToList(), usage.Total, whyCut is null ? AnswerTemplateOf(response.Text) : null);

                // the handler decides about an empty text
                return whyCut is null ? new TextAnswered(response.Text, usage.Total) : new PlanGenerationFailed(whyCut, usage.Total);
            }

            // before the calls are checked: each one is checked against all before it
            if (calls.Count + requested.Count > ExecutionPlan.MaxSteps)
                return new PlanGenerationFailed($"the model planned more than {ExecutionPlan.MaxSteps} steps", usage.Total);

            messages.AddRange(response.Messages);
            messages.Add(new ChatMessage(ChatRole.Tool, Judge(requested, tools, functions, calls, out var problems, cancellationToken)));
            usage.AddRejected(problems.Count);
            lastError = problems.FirstOrDefault();
        }

        return new PlanGenerationFailed($"the model did not finish the plan within {_options.MaximumIterations} responses", usage.Total);
    }

    // what the code of a provider throws, also while its client is made of the key; the text of such an error is never logged
    private static T OfProvider<T>(Func<T> call)
    {
        try
        {
            return call();
        }
        catch (Exception exception)
        {
            throw new ModelProviderException(exception);
        }
    }

    private static async Task<T> OfProviderAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (Exception exception)
        {
            throw new ModelProviderException(exception);
        }
    }

    // an adapter finds the tool of an answer by the id of its call, and gemini may send calls without one. The new content has no
    // raw part of the provider: the adapter would send that one, still without the id
    private static void GiveMissingCallIds(ChatResponse response, int iteration)
    {
        var number = 0;
        foreach (var contents in response.Messages.Select(m => m.Contents))
        {
            for (var i = 0; i < contents.Count; i++)
            {
                if (contents[i] is FunctionCallContent call && string.IsNullOrEmpty(call.CallId))
                    contents[i] = new FunctionCallContent($"dara_{iteration + 1}_{++number}", call.Name, call.Arguments)
                    {
                        AdditionalProperties = call.AdditionalProperties,
                        Exception = call.Exception
                    };
            }
        }
    }

    // every call of the response against the calls accepted before it and the calls before it in the response; one error rejects
    // the whole response, because the numbers of the later calls would move. The first problem is the one a failure reports
    private static List<AIContent> Judge(IReadOnlyList<FunctionCallContent> requested, IReadOnlyList<RunTool> tools,
        IReadOnlyDictionary<string, PlanningToolFunction> functions, List<ToolCall> calls, out IReadOnlyList<string> problems,
        CancellationToken cancellationToken)
    {
        var accepted = new List<ToolCall>();
        var errors = new List<string?>();
        foreach (var content in requested)
        {
            // a pattern of a parameter may be slow, and a run has its time
            cancellationToken.ThrowIfCancellationRequested();

            // a call with errors still takes its place, so the numbers the model counted stay
            if (!functions.TryGetValue(content.Name, out var function))
            {
                errors.Add($"{ErrorPrefix}{content.Name} is not a tool of this run, use only the tools you were given");
                accepted.Add(new ToolCall(new ToolId(new InstallationId(Guid.Empty), content.Name), []));
                continue;
            }

            var call = function.ToCall(content.Arguments);
            // an adapter that cannot read the arguments gives none and says why here; a tool without parameters needs none
            IReadOnlyList<string> broken = content.Exception is not null && function.HasParameters
                ? [$"the arguments of {content.Name} are not a JSON object"]
                : ToolCallRules.Check(tools, call, calls.Concat(accepted).ToList());
            errors.Add(broken.Count > 0 ? ErrorPrefix + string.Join("; ", broken) : null);
            accepted.Add(call);
        }

        problems = errors.OfType<string>().ToList();
        if (problems.Count == 0)
        {
            var first = calls.Count + 1;
            calls.AddRange(accepted);
            return requested.Select((c, i) => (AIContent)new FunctionResultContent(c.CallId, PlanningToolFunction.ResultOf(first + i))).ToList();
        }

        return requested.Select((c, i) => (AIContent)new FunctionResultContent(c.CallId, errors[i] ?? RejectedWithOthers)).ToList();
    }

    // null when the model ended by itself
    private static string? WhyCut(ChatFinishReason? reason)
    {
        if (reason == ChatFinishReason.Length)
            return "the model reached its limit of tokens before the end of the answer";

        return reason == ChatFinishReason.ContentFilter ? "the filter of the provider stopped the answer of the model" : null;
    }

    // the domain checks the references; an empty text is no template
    private static string? AnswerTemplateOf(string text)
    {
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static PlanGenerationFailed Failed(string reason, TokenUsage? usage = null)
    {
        return new PlanGenerationFailed(reason, usage ?? TokenUsage.None);
    }

    private static string Shorten(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= MaxAnswerLength ? trimmed : trimmed[..MaxAnswerLength] + "...";
    }

    private sealed class ModelProviderException(Exception cause) : Exception("the model provider failed")
    {
        public Exception Cause { get; } = cause;
    }
}
