using Dara.Server.Modules.Plugins.Domain.ClientPluginRegistries;
using Dara.Server.Modules.Plugins.Domain.CollectionSubscribers;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations.Events;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Dara.Server.Modules.Plugins.Domain.Plugins.Rules;
using static Dara.Server.Modules.Plugins.UnitTests.PluginSamples;

namespace Dara.Server.Modules.Plugins.UnitTests.PluginInstallations;

public class PluginInstallationTests
{
    private static readonly FunctionSignature Delete = Function("Files", "Delete", Parameter("path"));
    private static readonly FunctionSignature Copy = Function("Files", "Copy", Parameter("from"), Parameter("to"));

    private readonly Plugin _plugin;
    private readonly PluginInstallation _installation;

    public PluginInstallationTests()
    {
        var collection = Collection();
        _plugin = collection.AddSample(contents: Contents('a', [SaveFile, Delete]));
        var owner = CollectionSubscriber.Create(User(), [collection.Id]);
        _installation = ClientPluginRegistry.Create(new ClientId(Guid.NewGuid()), owner.Id).AddPlugin(_plugin, owner);
    }

    private void Confirm()
    {
        _installation.ConfirmInstalled(_plugin, _installation.TargetReleaseId, _plugin.FindRelease(_installation.TargetReleaseId)!.Hash);
    }

    private void ConfirmAndEnable()
    {
        Confirm();
        _installation.Enable();
    }

    [Fact]
    public void ConfirmationInstallsTheTargetWithDisabledFunctions()
    {
        Confirm();

        Assert.Equal(InstallationStatus.Installed, _installation.Status);
        Assert.Equal(_installation.TargetReleaseId, _installation.InstalledReleaseId);
        Assert.Equal(["Files.Save", "Files.Delete"], _installation.Functions.Select(f => f.FunctionName));
        Assert.All(_installation.Functions, f => Assert.False(f.IsEnabled));
        Assert.Equal(2, _installation.Version);
    }

    [Fact]
    public void ConfirmedReleaseMustBeTargetAndHashMustMatch()
    {
        AssertBroken<ConfirmedReleaseMustBeTargetRule>(() => _installation.ConfirmInstalled(_plugin, new PluginReleaseId(Guid.NewGuid()), Hash('a')));
        AssertBroken<ReportedHashMustMatchReleaseRule>(() => _installation.ConfirmInstalled(_plugin, _installation.TargetReleaseId, Hash('b')));

        _installation.ConfirmInstalled(_plugin, _installation.TargetReleaseId, Hash('A'));
        Assert.Equal(InstallationStatus.Installed, _installation.Status);
    }

    [Fact]
    public void ConfirmingAgainChangesNothing()
    {
        Confirm();
        _installation.ClearDomainEvents();

        Confirm();

        Assert.Equal(2, _installation.Version);
        Assert.Empty(_installation.DomainEvents);
    }

    [Fact]
    public void ConfirmationNeedsInstallationOfThePlugin()
    {
        var other = Sample(Contents('f'));

        Assert.Throws<ArgumentException>(() => _installation.ConfirmInstalled(other, other.CurrentReleaseId, Hash('f')));
    }

    [Fact]
    public void EnablingNeedsConfirmedRelease()
    {
        AssertBroken<PluginMustBeInstalledToEnableRule>(() => _installation.Enable());

        ConfirmAndEnable();

        Assert.True(_installation.IsEnabled);
    }

    [Fact]
    public void FunctionsChangeOnlyOnEnabledPlugin()
    {
        Confirm();

        AssertBroken<PluginMustBeEnabledToChangeFunctionsRule>(() => _installation.EnableFunction("Files.Save"));

        _installation.Enable();
        _installation.EnableFunction("Files.Save");

        Assert.True(_installation.Functions.Single(f => f.FunctionName == "Files.Save").IsEnabled);
        AssertBroken<FunctionMustBelongToInstallationRule>(() => _installation.EnableFunction("Files.Load"));
    }

    [Fact]
    public void AvailableFunctionsNeedEnabledPluginAndFunction()
    {
        Assert.Empty(_installation.GetAvailableFunctions());
        ConfirmAndEnable();
        Assert.Empty(_installation.GetAvailableFunctions());

        _installation.EnableFunction("Files.Save");

        Assert.Equal(["Files.Save"], _installation.GetAvailableFunctions().Select(f => f.FunctionName));
    }

    [Fact]
    public void DisablingPluginKeepsFunctionFlags()
    {
        ConfirmAndEnable();
        _installation.EnableFunction("Files.Delete");

        _installation.Disable();
        Assert.Empty(_installation.GetAvailableFunctions());

        _installation.Enable();
        Assert.Equal(["Files.Delete"], _installation.GetAvailableFunctions().Select(f => f.FunctionName));
    }

    [Fact]
    public void EveryChangeIsOneEventWithTheNextVersion()
    {
        ConfirmAndEnable();
        _installation.EnableFunction("Files.Save");
        _installation.EnableFunction("Files.Save");
        _installation.Enable();

        var versions = _installation.DomainEvents.OfType<PluginInstallationChangedDomainEvent>().Select(e => e.Version);
        Assert.Equal([1, 2, 3, 4], versions);
        Assert.Equal(4, _installation.Version);
    }

    [Fact]
    public void UpdateKeepsOldFunctionsUntilConfirmed()
    {
        ConfirmAndEnable();
        _installation.EnableFunction("Files.Save");
        _plugin.UploadRelease(Contents('b', [SaveFile, Copy]));

        _installation.UpdateToRelease(_plugin, _plugin.CurrentReleaseId);

        Assert.Equal(InstallationStatus.Updating, _installation.Status);
        Assert.Equal(["Files.Save", "Files.Delete"], _installation.Functions.Select(f => f.FunctionName));
        Assert.Equal(["Files.Save"], _installation.GetAvailableFunctions().Select(f => f.FunctionName));
    }

    [Fact]
    public void ConfirmedUpdateKeepsIdsAndFlagsByName()
    {
        ConfirmAndEnable();
        _installation.EnableFunction("Files.Save");
        var saveId = _installation.Functions.Single(f => f.FunctionName == "Files.Save").Id;
        _plugin.UploadRelease(Contents('b', [SaveFile, Copy]));
        _installation.UpdateToRelease(_plugin, _plugin.CurrentReleaseId);

        Confirm();

        Assert.Equal(InstallationStatus.Installed, _installation.Status);
        Assert.Equal(["Files.Save", "Files.Copy"], _installation.Functions.Select(f => f.FunctionName));
        var save = _installation.Functions.Single(f => f.FunctionName == "Files.Save");
        Assert.Equal(saveId, save.Id);
        Assert.True(save.IsEnabled);
        Assert.False(_installation.Functions.Single(f => f.FunctionName == "Files.Copy").IsEnabled);
    }

    [Fact]
    public void UpdateRules()
    {
        AssertBroken<ReleaseMustDifferFromTargetRule>(() => _installation.UpdateToRelease(_plugin, _installation.TargetReleaseId));
        AssertBroken<ReleaseMustBelongToPluginRule>(() => _installation.UpdateToRelease(_plugin, new PluginReleaseId(Guid.NewGuid())));

        _plugin.UploadRelease(Contents('b'));
        _plugin.Remove();

        AssertBroken<PluginMustNotBeRemovedRule>(() => _installation.UpdateToRelease(_plugin, _plugin.CurrentReleaseId));
    }

    [Fact]
    public void FailureOfTargetKeepsOldFunctions()
    {
        ConfirmAndEnable();
        _installation.EnableFunction("Files.Save");
        var first = _installation.TargetReleaseId;
        _plugin.UploadRelease(Contents('b'));
        _installation.UpdateToRelease(_plugin, _plugin.CurrentReleaseId);

        AssertBroken<FailureMustConcernTargetRule>(() => _installation.ReportFailure(first, "late"));
        _installation.ReportFailure(_installation.TargetReleaseId, "missing dependency");

        Assert.Equal(InstallationStatus.Failed, _installation.Status);
        Assert.Equal("missing dependency", _installation.FailureReason);
        Assert.Equal(["Files.Save"], _installation.GetAvailableFunctions().Select(f => f.FunctionName));

        Confirm();
        Assert.Equal(InstallationStatus.Installed, _installation.Status);
        Assert.Null(_installation.FailureReason);
    }

    [Fact]
    public void VariableValueMustMatchItsType()
    {
        var count = _plugin.DefineVariable("count", Integer with { Minimum = 1 }, "12");

        _installation.SetVariable(_plugin, count, "5");

        Assert.Equal("5", _installation.GetVariableValue(_plugin.FindVariable(count)!));
        AssertBroken<ValueMustMatchTypeRule>(() => _installation.SetVariable(_plugin, count, "0"));
        AssertBroken<VariableMustExistRule>(() => _installation.SetVariable(_plugin, new PluginVariableId(Guid.NewGuid()), "5"));
    }

    [Fact]
    public void ResetVariableBringsDefaultBack()
    {
        var count = _plugin.DefineVariable("count", Integer, "12");
        _installation.SetVariable(_plugin, count, "5");
        _installation.SetVariable(_plugin, count, "6");

        Assert.Equal("6", Assert.Single(_installation.VariableValues).ValueJson);

        _installation.ResetVariable(count);

        Assert.Empty(_installation.VariableValues);
        Assert.Equal("12", _installation.GetVariableValue(_plugin.FindVariable(count)!));
    }

    [Fact]
    public void AutoUpdateNeedsPluginThatAllowsIt()
    {
        AssertBroken<PluginMustAllowAutoUpdateRule>(() => _installation.SetAutoUpdate(true, _plugin));

        _plugin.SetAutoUpdatePolicy(true);
        _installation.SetAutoUpdate(true, _plugin);
        Assert.True(_installation.AutoUpdate);

        _plugin.SetAutoUpdatePolicy(false);
        _installation.SetAutoUpdate(false, _plugin);
        Assert.False(_installation.AutoUpdate);
    }

    [Fact]
    public void RepublishRaisesVersion()
    {
        _installation.Republish();

        Assert.Equal(2, _installation.Version);
    }
}
