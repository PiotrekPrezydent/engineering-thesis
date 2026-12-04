using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations.Events;
using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Rules;

namespace Dara.Modules.Plugins.Domain.PluginInstallations;

// one plugin on one client: wanted and confirmed release, switches and changed variable values; descriptions and
// signatures are read from the plugin
public class PluginInstallation : Entity, IAggregateRoot
{
    public PluginInstallationId Id { get; private set; }

    public ClientId ClientId { get; private set; }

    public PluginId PluginId { get; private set; }

    // set by the server, the client downloads and confirms it
    public PluginReleaseId TargetReleaseId { get; private set; }

    // set when the client confirmed the file with a matching hash
    public PluginReleaseId? InstalledReleaseId { get; private set; }

    // last failure of the target release, cleared by a confirmation or a new target
    public string? FailureReason { get; private set; }

    public bool IsEnabled { get; private set; }

    public bool AutoUpdate { get; private set; }

    // functions of the confirmed release, the same name keeps its id between releases
    public IReadOnlyList<InstalledFunction> Functions => _functions.AsReadOnly();
    private List<InstalledFunction> _functions;

    // only values the user changed, the rest is the default of the plugin
    public IReadOnlyList<VariableValue> VariableValues => _variableValues.AsReadOnly();
    private List<VariableValue> _variableValues;

    // raised by every change, consumers of the state event skip older versions
    public int Version { get; private set; }

    public InstallationStatus Status => (InstalledReleaseId, FailureReason) switch
    {
        (_, not null) => InstallationStatus.Failed,
        (null, null) => InstallationStatus.Pending,
        _ when InstalledReleaseId == TargetReleaseId => InstallationStatus.Installed,
        _ => InstallationStatus.Updating
    };

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginInstallation() { }
#pragma warning restore CS8618

    private PluginInstallation(ClientId clientId, Plugin plugin)
    {
        Id = new PluginInstallationId(Guid.NewGuid());
        ClientId = clientId;
        PluginId = plugin.Id;
        TargetReleaseId = plugin.CurrentReleaseId;
        _functions = [];
        _variableValues = [];

        AddDomainEvent(new PluginInstallationCreatedDomainEvent(Id, ClientId, PluginId));
        Changed();
    }

    // only through ClientPluginRegistry.AddPlugin: disabled, no functions until the first confirmation
    internal static PluginInstallation Create(ClientId clientId, Plugin plugin)
    {
        return new PluginInstallation(clientId, plugin);
    }

    // functions are matched with the new release only here, so orchestration never gets functions the client lacks
    public void ConfirmInstalled(Plugin plugin, PluginReleaseId releaseId, string reportedHash)
    {
        CheckPlugin(plugin);
        CheckRule(new ConfirmedReleaseMustBeTargetRule(TargetReleaseId, releaseId));

        var release = plugin.FindRelease(releaseId)!;
        CheckRule(new ReportedHashMustMatchReleaseRule(release.Hash, reportedHash));

        // a client confirms again after every start, that changes nothing
        if (Status == InstallationStatus.Installed)
        {
            return;
        }

        InstalledReleaseId = release.Id;
        FailureReason = null;
        ReconcileFunctions(release.Functions);
        Changed();
    }

    // functions of the confirmed release keep working
    public void ReportFailure(PluginReleaseId releaseId, string reason)
    {
        CheckRule(new FailureMustConcernTargetRule(TargetReleaseId, releaseId));

        FailureReason = string.IsNullOrWhiteSpace(reason) ? "unknown" : reason.Trim();
        Changed();
    }

    // only the target changes, functions of the confirmed release keep working until the client confirms the new one
    public void UpdateToRelease(Plugin plugin, PluginReleaseId releaseId)
    {
        CheckPlugin(plugin);
        CheckRule(new PluginMustNotBeRemovedRule(plugin.IsRemoved));
        CheckRule(new ReleaseMustBelongToPluginRule(plugin, releaseId));
        CheckRule(new ReleaseMustDifferFromTargetRule(TargetReleaseId, releaseId));

        TargetReleaseId = releaseId;
        FailureReason = null;
        Changed();
    }

    public void Enable()
    {
        CheckRule(new PluginMustBeInstalledToEnableRule(InstalledReleaseId));

        if (!IsEnabled)
        {
            IsEnabled = true;
            Changed();
        }
    }

    // function flags stay, enabling again brings the user's choice back
    public void Disable()
    {
        if (IsEnabled)
        {
            IsEnabled = false;
            Changed();
        }
    }

    public void EnableFunction(string functionName)
    {
        SwitchFunction(functionName, true);
    }

    public void DisableFunction(string functionName)
    {
        SwitchFunction(functionName, false);
    }

    // a value fits the variable type, so it fits every bound parameter too
    public void SetVariable(Plugin plugin, PluginVariableId variableId, string valueJson)
    {
        CheckPlugin(plugin);
        CheckRule(new VariableMustExistRule(plugin.Variables, variableId));
        CheckRule(new ValueMustMatchTypeRule(plugin.FindVariable(variableId)!.Type, valueJson));

        _variableValues = _variableValues
            .Where(v => v.VariableId != variableId)
            .Append(new VariableValue(variableId, valueJson))
            .ToList();
        Changed();
    }

    // back to the default of the plugin
    public void ResetVariable(PluginVariableId variableId)
    {
        if (_variableValues.Any(v => v.VariableId == variableId))
        {
            _variableValues = _variableValues.Where(v => v.VariableId != variableId).ToList();
            Changed();
        }
    }

    // turning it on needs a plugin that allows auto update, turning it off is always possible
    public void SetAutoUpdate(bool autoUpdate, Plugin plugin)
    {
        CheckPlugin(plugin);
        if (autoUpdate)
        {
            CheckRule(new PluginMustAllowAutoUpdateRule(plugin.AllowsAutoUpdate));
        }

        if (AutoUpdate != autoUpdate)
        {
            AutoUpdate = autoUpdate;
            Changed();
        }
    }

    // the plugin changed what the model sees, the state goes out again with a new version
    public void Republish()
    {
        Changed();
    }

    // computed, the plugin flag never changes function flags
    public IReadOnlyList<InstalledFunction> GetAvailableFunctions()
    {
        if (!IsEnabled || InstalledReleaseId is null)
        {
            return [];
        }

        return _functions.Where(f => f.IsEnabled).ToList();
    }

    // the value the client uses, the user's or the default of the plugin
    public string GetVariableValue(PluginVariable variable)
    {
        return _variableValues.FirstOrDefault(v => v.VariableId == variable.Id)?.ValueJson ?? variable.DefaultJson;
    }

    // only through the registry; the last state has no functions and a newer version, the handler deletes the row
    internal void Remove()
    {
        Changed();
        // the installation leaves the graph of relations
        AddDomainEvent(new PluginInstallationRemovedDomainEvent(Id, ClientId, PluginId));
    }

    private void SwitchFunction(string functionName, bool enabled)
    {
        CheckRule(new PluginMustBeEnabledToChangeFunctionsRule(IsEnabled));
        CheckRule(new FunctionMustBelongToInstallationRule(_functions, functionName));

        var function = _functions.Single(f => f.FunctionName == functionName);
        if (function.IsEnabled != enabled)
        {
            function.Switch(enabled);
            Changed();
        }
    }

    // same name keeps id and flag, so tools in orchestration survive the update; the instances stay for ef core
    private void ReconcileFunctions(IReadOnlyList<FunctionSignature> signatures)
    {
        _functions.RemoveAll(f => signatures.All(s => s.Name != f.FunctionName));

        foreach (var signature in signatures.Where(s => _functions.All(f => f.FunctionName != s.Name)))
        {
            _functions.Add(InstalledFunction.CreateDisabled(signature.Name));
        }
    }

    private void CheckPlugin(Plugin plugin)
    {
        if (plugin.Id != PluginId)
        {
            throw new ArgumentException($"Installation {Id.Value} is not of plugin {plugin.Id.Value}", nameof(plugin));
        }
    }

    private void Changed()
    {
        Version++;
        AddDomainEvent(new PluginInstallationChangedDomainEvent(Id, ClientId, Version));
    }
}
