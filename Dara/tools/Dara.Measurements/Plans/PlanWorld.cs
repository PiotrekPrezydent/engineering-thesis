using System.Collections.Concurrent;
using System.Text.Json;
using Dara.Clients.Sdk;
using Dara.Clients.Sdk.Events.ToolCalls;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Identity.Values;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Values;
using Dara.Contracts.Groups.Responses;
using Dara.Measurements.Common;
using Dara.Measurements.Servers;
using Dara.Plugins.Calendar.Functions;
using Dara.Plugins.Notes.Functions;

namespace Dara.Measurements.Plans;

// the group of the prompts: a phone that writes and has no functions, two rooms and a laptop with installed plugins
public sealed class PlanWorld : IAsyncDisposable
{
    private static readonly (string Name, string AppType, string[] Plugins)[] DeviceList =
    [
        ("Salon", "Tablet", ["Lights", "Music", "Announcer"]),
        ("Sypialnia", "Tablet", ["Lights", "Announcer"]),
        ("Laptop", "Pc", ["Files", "Notes", "Calculator", "Calendar", "Weather"])
    ];

    private readonly Devices _devices;
    private readonly List<DaraClient> _hosts = [];
    private readonly Dictionary<Guid, string> _names = [];
    private readonly HashSet<(Guid Installation, string Method)> _tools = [];
    private readonly Dictionary<(string Device, string Method, string Parameter), string?> _defaults = [];
    private readonly ConcurrentDictionary<Guid, DateTime> _firstCalls = [];
    private readonly string _data;

    private PlanWorld(Devices devices, string data)
    {
        _devices = devices;
        _data = data;
    }

    public DaraClient Author { get; private set; } = null!;
    public Panel Panel => _devices.Panel;
    public Guid GroupId { get; private set; }
    public Guid UserId => Author.UserId!.Value;
    public IReadOnlyDictionary<(string Device, string Method, string Parameter), string?> Defaults => _defaults;

    public static async Task<PlanWorld> CreateAsync(ServerStack stack, AnswerKey key, Func<Task> waitForQueues, CancellationToken cancellationToken)
    {
        var world = new PlanWorld(await Devices.SignInAsync(stack, cancellationToken), Path.Combine(stack.WorkFolder, "data"));
        try
        {
            await world.BuildAsync(key, waitForQueues, cancellationToken);
            return world;
        }
        catch
        {
            await world.DisposeAsync();
            throw;
        }
    }

    // the notes, the calendar and the files have only what the executed prompts read or remove
    public void ResetData()
    {
        foreach (var folder in new[] { "files", "notes", "calendar" })
        {
            var path = Path.Combine(_data, folder);
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
            Directory.CreateDirectory(path);
        }

        File.WriteAllText(Path.Combine(_data, "files", "lista.txt"), "mleko\nchleb\nmasło\n");
        new Notes().AddNote("Przepis na żurek", "zakwas, biała kiełbasa, majeranek", notesFolder: Path.Combine(_data, "notes"));
        var calendar = new Calendar();
        calendar.AddEvent("przegląd auta", DateTime.Today.AddHours(17), 60, dataFolder: Path.Combine(_data, "calendar"));
        calendar.AddEvent("zebranie", DateTime.Today.AddDays(1).AddHours(18), 60, dataFolder: Path.Combine(_data, "calendar"));
    }

    // the server gives a run the tools of the moment of the prompt, so a lost device would make the prompt another one
    public void CheckTools(AgentRunResponse run)
    {
        var tools = run.Tools.Select(t => (t.InstallationId, t.MethodKey)).ToHashSet();
        if (!tools.SetEquals(_tools))
            throw new InvalidOperationException($"a run had {tools.Count} functions instead of {_tools.Count}, a device or a plugin was missing");
    }

    public IReadOnlyList<PlannedStep> StepsOf(AgentRunResponse run)
    {
        return run.Steps.Select(s => new PlannedStep(s.Number, _names[s.InstallationId], s.MethodKey,
            JsonDocument.Parse(s.ArgumentsJson).RootElement)).ToList();
    }

    public Task WhenStepsDoneAsync(CancellationToken cancellationToken)
    {
        return Task.WhenAll(_hosts.Select(h => h.WhenToolCallsDoneAsync(cancellationToken)));
    }

    // the moment when a device started the first method of the run, null when no method started
    public DateTime? FirstCallAt(Guid agentRunId) => _firstCalls.TryGetValue(agentRunId, out var at) ? at : null;

    public ValueTask DisposeAsync() => _devices.DisposeAsync();

    private async Task BuildAsync(AnswerKey key, Func<Task> waitForQueues, CancellationToken cancellationToken)
    {
        ResetData();
        Author = await _devices.AddAsync("Telefon", ClientKinds.Basic, "Phone", cancellationToken);
        foreach (var (name, appType, _) in DeviceList)
        {
            var host = await _devices.AddAsync(name, ClientKinds.PluginHost, appType, cancellationToken);
            host.EventRaised += e =>
            {
                if (e is ToolCallStarted { AgentRunId: { } run })
                    _firstCalls.TryAdd(run, DateTime.UtcNow);
            };
            _hosts.Add(host);
        }

        await waitForQueues();
        GroupId = await Devices.GroupAsync("Dom", [Author, .. _hosts], cancellationToken);
        IReadOnlyList<PluginSummaryResponse> plugins = [];
        await Wait.UntilAsync("plugins of the storage server", TimeSpan.FromMinutes(2), async () =>
        {
            plugins = (await Author.Api.Plugins.ListAsync(cancellationToken: cancellationToken)).Items;
            return DeviceList.SelectMany(d => d.Plugins).All(p => plugins.Any(x => IsNamed(x, p)));
        }, cancellationToken);

        foreach (var ((name, _, needed), host) in DeviceList.Zip(_hosts))
            foreach (var plugin in needed)
                await InstallAsync(name, host, plugins.Single(p => IsNamed(p, plugin)).Id, cancellationToken);

        await waitForQueues();
        CheckKey(key);
    }

    private async Task InstallAsync(string device, DaraClient host, Guid pluginId, CancellationToken cancellationToken)
    {
        var id = (await host.Api.Installations.InstallAsync(pluginId, cancellationToken)).Id;
        InstallationResponse installation = null!;
        await Wait.UntilAsync($"installed plugin on {device}", TimeSpan.FromMinutes(2), async () =>
        {
            installation = await host.Api.Installations.GetAsync(id, cancellationToken);
            return installation.FailureReason is null
                ? installation.Status == InstallationStatuses.Installed
                : throw new InvalidOperationException($"{installation.PluginName} on {device}: {installation.FailureReason}");
        }, cancellationToken);

        // the owner of a device fixes these, the model never sees them: the only light of a room and the folders of the series
        var fixedValues = new Dictionary<string, string>
        {
            ["rooms"] = device.ToLowerInvariant(),
            ["rootFolder"] = Path.Combine(_data, "files"),
            ["notesFolder"] = Path.Combine(_data, "notes"),
            ["dataFolder"] = Path.Combine(_data, "calendar")
        };
        var settings = installation.Methods.SelectMany(m => m.Parameters.Where(p => fixedValues.ContainsKey(p.Name))
            .Select(p => new InstallationSettingRequest(InstallationSettingKinds.FixedParameterValue, m.Key, p.Name, JsonSerializer.Serialize(fixedValues[p.Name])))).ToList();
        if (settings.Count > 0)
            await host.Api.Installations.ChangeSettingsAsync(id, settings, cancellationToken);

        _names[id] = device;
        foreach (var method in installation.Methods)
        {
            _tools.Add((id, method.Key));
            foreach (var parameter in method.Parameters)
                _defaults[(device, method.Key, parameter.Name)] = parameter.DefaultJson;
        }
    }

    // a renamed function would make every plan wrong without a word
    private void CheckKey(AnswerKey key)
    {
        foreach (var prompt in key.Prompts)
            foreach (var step in prompt.CorrectPlans.SelectMany(p => p))
            {
                foreach (var method in step.Methods)
                    if (!_tools.Any(t => _names[t.Installation] == step.Device && t.Method == method))
                        throw new Refusal($"the answer key of {prompt.Id} names {method}, {step.Device} does not have it");

                foreach (var argument in step.Arguments.Keys)
                    if (!step.Methods.Any(m => _defaults.ContainsKey((step.Device, m, argument))))
                        throw new Refusal($"the answer key of {prompt.Id} names the argument {argument}, {string.Join(" and ", step.Methods)} do not have it");
            }

        var known = _tools.Select(t => t.Method).Concat(_defaults.Keys.Select(p => $"{p.Method}.{p.Parameter}")).ToHashSet();
        var unknown = key.ReadOnly.Concat(key.Harmless).Concat(key.HarmlessValues.Keys).Concat(key.Patterns.Keys).Where(n => !known.Contains(n)).ToList();
        if (unknown.Count > 0)
            throw new Refusal($"the answer key names {string.Join(", ", unknown)}, no device has it");
    }

    private static bool IsNamed(PluginSummaryResponse plugin, string name)
    {
        return plugin.Name == name || plugin.Name.EndsWith("." + name, StringComparison.Ordinal);
    }
}
