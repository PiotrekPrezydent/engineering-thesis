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

    private const string ExecutionUnit = "execute";
    private const int ProviderErrorLimit = 5;

    // longer than the limits of the server, ten minutes for a plan and five for a call, so the server says what went wrong
    private static readonly TimeSpan RunLimit = TimeSpan.FromMinutes(11);
    private static readonly JsonSerializerOptions StepsJson = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly Dictionary<string, string> Headers = new()
    {
        [PlansFile] = "run_id,provider,model,prompt_id,repetition,status,steps_json,class,started_at",
        [TimesFile] = "run_id,provider,model,prompt_id,repetition,status,failure_reason,planning_ms,input_tokens,output_tokens",
        [ExecutionsFile] = "run_id,provider,model,prompt_id,status,failure_reason,steps_json,class,answer,planning_ms,execution_ms,started_at"
    };

    private readonly SqlServer _sql;
    private readonly ServerStack _stack;
    private readonly SeriesFolder _series;
    private readonly AnswerKey _key;
    private readonly IReadOnlyList<ModelChoice> _models;
    private readonly TimeSpan _pause;
    private readonly Dictionary<ModelChoice, Guid> _configurations = [];
    private PlanWorld _world = null!;
    private PlanJudge _judge = null!;
    private ModelChoice? _chosen;

    private PlansMode(SqlServer sql, ServerStack stack, SeriesFolder series, AnswerKey key, IReadOnlyList<ModelChoice> models, TimeSpan pause)
    {
        _sql = sql;
        _stack = stack;
        _series = series;
        _key = key;
        _models = models;
        _pause = pause;
    }

    public static async Task RunAsync(IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        var options = new Options(args, ["--out", "--model", "--prompts", "--repetitions", "--seed", "--pause"], ["--no-execute", "--trial"]);
        var key = AnswerKey.Read();
        var models = options.All("--model").Select(ModelChoice.Parse).ToList();
        if (models.Count == 0)
            throw new Refusal("--model is missing");
        if (models.Select(m => m.Name).Distinct().Count() < models.Count)
            throw new Refusal("a model is given twice");
        if (models.Any(m => m.IsDev) && models.Count > 1)
            throw new Refusal("dev is not a model, it goes alone and only measures the time of the server");

        var isDev = models[0].IsDev;
        var allowed = key.Prompts.Where(p => !isDev || p.Dev is not null).Select(p => p.Id).ToList();
        var prompts = options.FindList("--prompts") ?? allowed;
        if (prompts.Except(allowed).ToList() is { Count: > 0 } unknown)
            throw new Refusal($"no prompt {string.Join(", ", unknown)}{(isDev ? " for dev" : "")}");
        if (prompts.Count == 0 || prompts.Distinct().Count() < prompts.Count)
            throw new Refusal("--prompts is empty or names a prompt twice");

        var repetitions = options.FindNumber("--repetitions") ?? (isDev ? 5 : 10);
        if (repetitions == 0)
            throw new Refusal("--repetitions is at least 1");

        // the steps of B and C really depend on each other or on more devices, so these are the prompts worth executing
        var executed = options.Has("--no-execute") || isDev ? [] : prompts.Where(p => key.Prompt(p).Category is "B" or "C").ToList();
        var build = ServerBuild.Find();
        var isWhole = prompts.Count == allowed.Count && repetitions == (isDev ? 5 : 10) && (isDev || models.Select(m => m.Provider).Distinct().Count() == 2 && models.Count == 2);
        TrialRule.Check(options.Has("--trial"), build, isWhole ? [] : ["not all prompts, repetitions or two models of different providers"]);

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

        series.BeginSession(args);
        await using var stack = new ServerStack(sql, build, series.Definition.Id);
        await stack.StartAsync(keepData: true, null, cancellationToken);
        await using (var mode = new Lifetime(new PlansMode(sql, stack, series, key, models, TimeSpan.FromMilliseconds(options.FindNumber("--pause") ?? 0))))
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
        _judge = new PlanJudge(_world.Defaults);
        await PrepareModelsAsync(cancellationToken);
        await WarmUpAsync(cancellationToken);

        var providerErrors = 0;
        foreach (var unit in _series.Remaining)
        {
            var parts = unit.Split(' ', 3);
            var prompt = _key.Prompt(parts[0]);
            var model = _models.Single(m => m.Name == parts[2]);
            var isExecution = parts[1] == ExecutionUnit;
            _series.Begin(unit);
            if (isExecution)
                _world.ResetData();

            var run = await PlanAsync(prompt, model, cancellationToken);
            var result = Judge(prompt, run);
            if (isExecution)
                run = await ExecuteAsync(run, cancellationToken);
            else if (run.Status == AgentRunStatuses.AwaitingApproval)
                await _world.Author.Api.AgentRuns.RejectAsync(run.AgentRunId, cancellationToken);

            await SaveAsync(unit, prompt, model, isExecution ? null : parts[1], run, result, cancellationToken);
            Console.WriteLine($"{_series.DoneCount}/{_series.Definition.Units.Count} {unit}: {run.Status}, {result}");

            providerErrors = result == PlanClass.ProviderError ? providerErrors + 1 : 0;
            if (providerErrors == ProviderErrorLimit)
                throw new InvalidOperationException($"{providerErrors} errors of the provider in a row, the last one: {run.FailureReason}");
            if (_pause > TimeSpan.Zero)
                await Task.Delay(_pause, cancellationToken);
        }
    }

    private async Task PrepareModelsAsync(CancellationToken cancellationToken)
    {
        var keys = await WaitForKeysAsync(cancellationToken);
        var saved = (await _world.Panel.ConfigurationsAsync(_world.UserId, cancellationToken)).Items;
        foreach (var model in _models.Append(ModelChoice.Parse(ModelChoice.Dev)).Distinct())
            _configurations[model] = saved.FirstOrDefault(c => c.Name == model.Name)?.AgentConfigurationId
                ?? await _world.Panel.AddConfigurationAsync(_world.UserId, new SaveAgentConfigurationRequest(model.Name, model.Provider, model.Model,
                    keys.GetValueOrDefault(model.Provider), model.Endpoint, ""), cancellationToken);
    }

    // the first runs after a start of the server are slower and they show whether every function is there, so they cost
    // nothing and are not saved
    private async Task WarmUpAsync(CancellationToken cancellationToken)
    {
        var dev = ModelChoice.Parse(ModelChoice.Dev);
        foreach (var prompt in _key.Prompts.Where(p => p.Dev is not null))
        {
            var run = await PlanAsync(prompt, dev, cancellationToken);
            if (Judge(prompt, run) is not PlanClass.Correct and var result)
                throw new InvalidOperationException($"the answer key does not fit the server, {prompt.Id} on dev is {result}: {run.FailureReason}");

            await _world.Author.Api.AgentRuns.RejectAsync(run.AgentRunId, cancellationToken);
        }
    }

    // the owner of a key types it into the panel of the measured server, so this program never sees it
    private async Task<Dictionary<string, Guid?>> WaitForKeysAsync(CancellationToken cancellationToken)
    {
        var providers = _models.Where(m => !m.IsDev).Select(m => m.Provider).Distinct().ToList();
        var keys = new Dictionary<string, Guid?>();
        var asked = false;
        await Wait.UntilAsync("api key in the panel", TimeSpan.FromMinutes(30), async () =>
        {
            foreach (var key in (await _world.Panel.ApiKeysAsync(_world.UserId, cancellationToken)).Items)
                keys[key.ProviderName.ToLowerInvariant()] = key.ApiKeyId;

            var missing = providers.Where(p => !keys.ContainsKey(p)).ToList();
            if (missing.Count > 0 && !asked)
            {
                var path = Path.Combine(_stack.WorkFolder, "panel.txt");
                await File.WriteAllTextAsync(path, $"http://localhost:{_stack.Url.Port}/my/account/agent\nlogin: {ServerStack.AdminLogin}\npassword: {_stack.AdminPassword}\n", cancellationToken);
                Console.WriteLine($"waiting up to 30 minutes for api keys of {string.Join(", ", missing)}: add them in the panel, its address and account are in {path}");
                asked = true;
            }

            return missing.Count == 0;
        }, cancellationToken, TimeSpan.FromSeconds(1));
        return keys;
    }

    private async Task<AgentRunResponse> PlanAsync(PromptKey prompt, ModelChoice model, CancellationToken cancellationToken)
    {
        var api = _world.Author.Api;
        if (_chosen != model)
            await api.Groups.ChooseAgentAsync(_world.GroupId, _configurations[model], cancellationToken);
        _chosen = model;

        var sent = await api.Groups.SendMessageAsync(_world.GroupId, MessageChannels.Agent, model.IsDev ? prompt.Dev! : prompt.Text, cancellationToken);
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

    private string Judge(PromptKey prompt, AgentRunResponse run)
    {
        if (run.Status == AgentRunStatuses.PlanGenerationFailed)
            return PlanJudge.ClassOfFailure(run.FailureReason ?? "");

        return _judge.Judge(prompt, _world.StepsOf(run));
    }

    private async Task SaveAsync(string unit, PromptKey prompt, ModelChoice model, string? repetition, AgentRunResponse run, string result, CancellationToken cancellationToken)
    {
        // the exact times lie only in the database of the server
        var (planning, execution) = (await _sql.QueryAsync(_stack.GroupsDatabase,
            "SELECT DATEDIFF_BIG(microsecond, StartedAt, COALESCE(PlanCreatedAt, EndedAt)) / 1000.0, DATEDIFF_BIG(microsecond, DecidedAt, EndedAt) / 1000.0 FROM AgentRuns WHERE Id = @id",
            r => (Read(r, 0), Read(r, 1)), cancellationToken, new SqlParameter("@id", run.AgentRunId)))[0];

        var steps = JsonSerializer.Serialize(_world.StepsOf(run), StepsJson);
        var rows = new Dictionary<string, string>();
        if (repetition is null)
            rows[ExecutionsFile] = Csv.Row(run.AgentRunId, model.Provider, model.Model, prompt.Id, run.Status, run.FailureReason, steps, result, run.Answer, planning, execution, run.StartedAt);
        else
        {
            rows[PlansFile] = Csv.Row(run.AgentRunId, model.Provider, model.Model, prompt.Id, repetition, run.Status, steps, result, run.StartedAt);
            rows[TimesFile] = Csv.Row(run.AgentRunId, model.Provider, model.Model, prompt.Id, repetition, run.Status, run.FailureReason, planning, run.InputTokens, run.OutputTokens);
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
