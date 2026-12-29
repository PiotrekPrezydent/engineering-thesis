using System.Data;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Values;
using Dara.Measurements.Common;
using Dara.Measurements.Series;
using Dara.Measurements.Servers;
using Microsoft.Data.SqlClient;

namespace Dara.Measurements.Plans;

// the quality of plans: every prompt several times for every model, one at a time and in a random order. A plan is read
// and rejected, so no attempt changes what the next one sees; after all attempts some prompts are executed once to the end
public sealed class PlansMode
{
    public const string PlansFile = "plans.csv";
    public const string TimesFile = "plan-times.csv";
    public const string ExecutionsFile = "executions.csv";

    public const string ErrorsFile = "provider-errors.csv";

    private const string ExecutionUnit = "execute";
    public const string WarmUp = "warm-up";
    private const int ModelCount = 2;

    // the limits of requests a minute are over after one wait
    private const int ProviderErrorLimit = 5;
    private static readonly TimeSpan ProviderErrorWait = TimeSpan.FromMinutes(1);

    // longer than the limits of the server, ten minutes for a plan and five for a call, so the server says what went wrong
    private static readonly TimeSpan RunLimit = TimeSpan.FromMinutes(11);
    private static readonly JsonSerializerOptions StepsJson = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly Dictionary<string, string> Headers = new()
    {
        [PlansFile] = "run_id,provider,model,prompt_id,repetition,status,steps_json,class,expected_effect,answer,started_at",
        [TimesFile] = "run_id,provider,model,prompt_id,repetition,status,failure_reason,planning_ms,input_tokens,output_tokens,responses,rejected_calls",
        [ExecutionsFile] = "run_id,provider,model,prompt_id,status,failure_reason,steps_json,class,expected_effect,answer,planning_ms,execution_ms,first_call_ms,started_at",
        [ErrorsFile] = "run_id,provider,model,prompt_id,repetition,failure_reason,started_at"
    };

    private readonly SqlServer _sql;
    private readonly ServerStack _stack;
    private readonly SeriesFolder _series;
    private readonly AnswerKey _key;
    private readonly IReadOnlyList<ModelChoice> _models;
    private readonly IReadOnlyList<ProviderKey> _keys;
    private readonly TimeSpan _pause;
    private readonly PlanningLog _log;
    private readonly Dictionary<ModelChoice, Guid> _configurations = [];
    private PlanWorld _world = null!;
    private PlanJudge _judge = null!;
    private ModelChoice? _chosen;

    private PlansMode(SqlServer sql, ServerStack stack, SeriesFolder series, AnswerKey key, IReadOnlyList<ModelChoice> models,
        IReadOnlyList<ProviderKey> keys, TimeSpan pause)
    {
        _sql = sql;
        _stack = stack;
        _series = series;
        _key = key;
        _models = models;
        _keys = keys;
        _pause = pause;
        _log = new PlanningLog(stack.ApiLogPath);
    }

    public static async Task RunAsync(IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        var options = new Options(args, ["--out", "--model", "--set", "--prompts", "--repetitions", "--seed", "--pause"], ["--no-execute", "--trial"]);
        var key = AnswerKey.Read(options.Find("--set") ?? AnswerKey.DefaultSet);
        var models = options.All("--model").Select(ModelChoice.Parse).ToList();
        if (models.Count == 0)
            throw new Refusal("--model is missing");
        if (models.Select(m => m.Name).Distinct().Count() < models.Count)
            throw new Refusal("a model is given twice");

        var allowed = key.Prompts.Select(p => p.Id).ToList();
        var prompts = options.FindList("--prompts") ?? allowed;
        if (prompts.Except(allowed).ToList() is { Count: > 0 } unknown)
            throw new Refusal($"no prompt {string.Join(", ", unknown)}");
        if (prompts.Count == 0 || prompts.Distinct().Count() < prompts.Count)
            throw new Refusal("--prompts is empty or names a prompt twice");

        var repetitions = options.FindNumber("--repetitions") ?? key.Repetitions;
        if (repetitions == 0)
            throw new Refusal("--repetitions is at least 1");

        // the steps of B and C really depend on each other or on more devices, so these are the prompts worth executing
        var executed = options.Has("--no-execute") ? [] : prompts.Where(p => key.Prompt(p).Category is "B" or "C").ToList();
        var build = ServerBuild.Find();
        var isWhole = prompts.Count == allowed.Count && repetitions == key.Repetitions && models.Count == ModelCount;
        TrialRule.Check(options.Has("--trial"), build, isWhole ? [] : ["not all prompts, repetitions or two models"]);

        var keys = ProviderKey.Take(models);
        var sql = SqlServer.FromEnvironment();
        var settings = SeriesSettings.Common(build, await sql.VersionAsync(cancellationToken));
        settings["models"] = new JsonArray(models.Select(m => (JsonNode)new JsonObject { ["provider"] = m.Provider, ["model"] = m.Model, ["endpoint"] = m.Endpoint }).ToArray());
        settings["prompts"] = string.Join(',', prompts);
        settings["repetitions"] = repetitions;
        settings["executed"] = string.Join(',', executed);
        settings["answerKey"] = key.Hash;

        using var series = SeriesFolder.Open(options.Get("--out"), "plans", options.Has("--trial"), settings, options.FindNumber("--seed"), Order, Headers);
        Console.WriteLine($"series {series.Definition.Id} in {series.Path}: {series.DoneCount} of {series.Definition.Units.Count} done");
        if (series.Remaining.Count == 0)
            return;

        series.BeginSession(args, TimeProvider.System);
        await using var stack = new ServerStack(sql, build, series.Definition.Id);
        await stack.StartAsync(keepData: true, null, cancellationToken);
        await using (var mode = new Lifetime(new PlansMode(sql, stack, series, key, models, keys, TimeSpan.FromMilliseconds(options.FindNumber("--pause") ?? 0))))
            await mode.Value.MeasureAsync(cancellationToken);

        await stack.RemoveAsync(cancellationToken);
        Console.WriteLine($"done; next: Dara.Measurements analyze {series.Path}");

        IReadOnlyList<string> Order(int seed)
        {
            var attempts = models.SelectMany(m => prompts.SelectMany(p => Enumerable.Range(1, repetitions).Select(r => UnitOf(p, r.ToString(), m)))).ToList();
            return [.. RandomOrder.Of(attempts, seed), .. models.SelectMany(m => executed.Select(p => UnitOf(p, ExecutionUnit, m)))];
        }
    }

    private static string UnitOf(string prompt, string repetition, ModelChoice model) => $"{prompt} {repetition} {model.Name}";

    private async Task MeasureAsync(CancellationToken cancellationToken)
    {
        _world = await PlanWorld.CreateAsync(_stack, _key, () => _sql.WaitForEmptyQueuesAsync(_series.Definition.Id, cancellationToken), cancellationToken);
        _judge = new PlanJudge(_key, _world.Defaults);
        await PrepareModelsAsync(cancellationToken);
        await WarmUpAsync(cancellationToken);

        foreach (var unit in _series.Remaining)
        {
            var parts = unit.Split(' ', 3);
            var prompt = _key.Prompt(parts[0]);
            var model = _models.Single(m => m.Name == parts[2]);
            var isExecution = parts[1] == ExecutionUnit;
            _series.Begin(unit);
            if (isExecution)
                _world.ResetData();

            var (run, result) = await PlanUntilAnsweredAsync(prompt, parts[1], model, cancellationToken);
            if (isExecution)
                run = await ExecuteAsync(run, cancellationToken);
            else if (run.Status == AgentRunStatuses.AwaitingApproval)
                await _world.Author.Api.AgentRuns.RejectAsync(run.AgentRunId, cancellationToken);

            await SaveAsync(unit, prompt, model, isExecution ? null : parts[1], run, result, cancellationToken);
            Console.WriteLine($"{_series.DoneCount}/{_series.Definition.Units.Count} {unit}: {run.Status}, {result.Class}{(result.HasExpectedEffect ? ", expected effect" : "")}");
            if (_pause > TimeSpan.Zero)
                await Task.Delay(_pause, cancellationToken);
        }
    }

    private async Task PrepareModelsAsync(CancellationToken cancellationToken)
    {
        var keys = await SaveKeysAsync(cancellationToken);
        var saved = (await _world.Panel.ConfigurationsAsync(_world.UserId, cancellationToken)).Items;
        foreach (var model in _models)
            _configurations[model] = saved.FirstOrDefault(c => c.Name == model.Name)?.AgentConfigurationId
                ?? await _world.Panel.AddConfigurationAsync(_world.UserId, new SaveAgentConfigurationRequest(model.Name, model.Provider, model.Model,
                    keys.TryGetValue(model.Provider, out var key) ? key : null, model.Endpoint, ""), cancellationToken);
    }

    // the first run after a start of the server is slower, so every model plans one prompt that is not saved
    private async Task WarmUpAsync(CancellationToken cancellationToken)
    {
        foreach (var model in _models)
        {
            var (run, _) = await PlanUntilAnsweredAsync(_key.Prompts[0], WarmUp, model, cancellationToken);
            if (run.Status == AgentRunStatuses.AwaitingApproval)
                await _world.Author.Api.AgentRuns.RejectAsync(run.AgentRunId, cancellationToken);
        }
    }

    // a start of the program brings the key again, so a changed one replaces the key of the start before
    private async Task<Dictionary<string, Guid>> SaveKeysAsync(CancellationToken cancellationToken)
    {
        var saved = (await _world.Panel.ApiKeysAsync(_world.UserId, cancellationToken)).Items;
        var ids = new Dictionary<string, Guid>();
        foreach (var key in _keys)
        {
            if (saved.FirstOrDefault(k => k.ProviderName == key.Provider) is { } old)
            {
                await _world.Panel.ChangeApiKeyAsync(_world.UserId, old.ApiKeyId, new ChangeApiKeyRequest(null, key.Value), cancellationToken);
                ids[key.Provider] = old.ApiKeyId;
            }
            else
            {
                ids[key.Provider] = await _world.Panel.AddApiKeyAsync(_world.UserId, new AddApiKeyRequest(key.Provider, key.Provider, key.Value), cancellationToken);
            }
        }

        return ids;
    }

    // an error of the provider is not an answer of the model: it goes to a file of its own and the same prompt is sent again.
    // Errors that do not stop, like the limit of requests a day, end the program and the unit stays for the next start
    private async Task<(AgentRunResponse Run, Judgement Result)> PlanUntilAnsweredAsync(PromptKey prompt, string repetition, ModelChoice model, CancellationToken cancellationToken)
    {
        for (var errors = 1; ; errors++)
        {
            var run = await PlanAsync(prompt, model, cancellationToken);
            var result = Judge(prompt, run);
            if (result.Class != PlanClass.ProviderError)
                return (run, result);

            _series.Add(ErrorsFile, Csv.Row(run.AgentRunId, model.Provider, model.Model, prompt.Id, repetition, run.FailureReason, run.StartedAt));
            Console.WriteLine($"{prompt.Id} {repetition} {model.Name}: {run.FailureReason}");
            if (errors == ProviderErrorLimit)
                throw new InvalidOperationException($"{errors} errors of the provider in a row, the last one: {run.FailureReason}. Start the same command again later, it goes on from here");

            await Task.Delay(ProviderErrorWait, cancellationToken);
        }
    }

    private async Task<AgentRunResponse> PlanAsync(PromptKey prompt, ModelChoice model, CancellationToken cancellationToken)
    {
        var api = _world.Author.Api;
        if (_chosen != model)
            await api.Groups.ChooseAgentAsync(_world.GroupId, _configurations[model], cancellationToken);
        _chosen = model;

        var sent = await api.Groups.SendMessageAsync(_world.GroupId, MessageChannels.Agent, prompt.Text, cancellationToken);
        var id = sent.AgentRunId ?? throw new InvalidOperationException("a message for the agent started no run");
        var run = await WaitForAsync(id, s => s is AgentRunStatuses.AwaitingApproval or AgentRunStatuses.Completed or AgentRunStatuses.PlanGenerationFailed or AgentRunStatuses.Cancelled, cancellationToken);
        if (run.Status == AgentRunStatuses.Cancelled)
            throw new InvalidOperationException($"the server cancelled the run: {run.FailureReason}");
        _world.CheckTools(run);
        if (run.ModelName != model.Model || !string.Equals(run.ProviderName, model.Provider, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"the run went to {run.ProviderName}:{run.ModelName} instead of {model.Name}");
        if (run.FailureReason is { } reason && PlanJudge.IsSetupError(reason))
            throw new InvalidOperationException($"the setup of {model.Name} is wrong: {reason}");

        return run;
    }

    private async Task<AgentRunResponse> ExecuteAsync(AgentRunResponse run, CancellationToken cancellationToken)
    {
        if (run.Status != AgentRunStatuses.AwaitingApproval)
            return run;

        await _world.Author.Api.AgentRuns.ApproveAsync(run.AgentRunId, cancellationToken);
        run = await WaitForAsync(run.AgentRunId, s => s is AgentRunStatuses.Completed or AgentRunStatuses.Failed or AgentRunStatuses.Cancelled, cancellationToken);
        await _world.WhenStepsDoneAsync(cancellationToken);
        return run;
    }

    private async Task<AgentRunResponse> WaitForAsync(Guid id, Func<string, bool> isEnd, CancellationToken cancellationToken)
    {
        AgentRunResponse? run = null;
        await Wait.UntilAsync($"end of the run {id}", RunLimit, async () =>
        {
            run = await _world.Author.Api.AgentRuns.GetAsync(id, cancellationToken);
            return run is not null && isEnd(run.Status);
        }, cancellationToken);
        return run!;
    }

    private Judgement Judge(PromptKey prompt, AgentRunResponse run)
    {
        if (run.Status == AgentRunStatuses.PlanGenerationFailed)
            return new Judgement(PlanJudge.ClassOfFailure(run.FailureReason ?? ""), HasExpectedEffect: false);

        // the server tells the model the local date of the start of the run, and it runs on this computer
        return _judge.Judge(prompt, _world.StepsOf(run), DateOnly.FromDateTime(run.StartedAt.ToLocalTime()));
    }

    private async Task SaveAsync(string unit, PromptKey prompt, ModelChoice model, string? repetition, AgentRunResponse run, Judgement result, CancellationToken cancellationToken)
    {
        // the exact times lie only in the database of the server
        var (planning, execution, decidedAt) = (await _sql.QueryAsync(_stack.GroupsDatabase,
            "SELECT DATEDIFF_BIG(microsecond, StartedAt, COALESCE(PlanCreatedAt, EndedAt)) / 1000.0, DATEDIFF_BIG(microsecond, DecidedAt, EndedAt) / 1000.0, DecidedAt FROM AgentRuns WHERE Id = @id",
            r => (Read(r, 0), Read(r, 1), r.IsDBNull(2) ? (DateTime?)null : r.GetDateTime(2)), cancellationToken, new SqlParameter("@id", run.AgentRunId)))[0];

        var (responses, rejectedCalls) = await _log.ReadAsync(run.AgentRunId, cancellationToken);
        var steps = JsonSerializer.Serialize(_world.StepsOf(run), StepsJson);
        var effect = result.HasExpectedEffect ? "true" : "false";
        var rows = new Dictionary<string, string>();
        if (repetition is null)
        {
            // the server and the devices share the clock of this computer
            var firstCall = (_world.FirstCallAt(run.AgentRunId) - decidedAt)?.TotalMilliseconds;
            rows[ExecutionsFile] = Csv.Row(run.AgentRunId, model.Provider, model.Model, prompt.Id, run.Status, run.FailureReason, steps, result.Class, effect, run.Answer, planning, execution, firstCall, run.StartedAt);
        }
        else
        {
            rows[PlansFile] = Csv.Row(run.AgentRunId, model.Provider, model.Model, prompt.Id, repetition, run.Status, steps, result.Class, effect, run.Answer, run.StartedAt);
            rows[TimesFile] = Csv.Row(run.AgentRunId, model.Provider, model.Model, prompt.Id, repetition, run.Status, run.FailureReason, planning, run.InputTokens, run.OutputTokens, responses, rejectedCalls);
        }

        _series.Complete(unit, rows);

        static double? Read(IDataRecord row, int column) => row.IsDBNull(column) ? null : (double)row.GetDecimal(column);
    }

    // the devices leave the server before it stops
    private sealed class Lifetime(PlansMode mode) : IAsyncDisposable
    {
        public PlansMode Value => mode;

        public ValueTask DisposeAsync() => mode._world is null ? ValueTask.CompletedTask : mode._world.DisposeAsync();
    }
}
