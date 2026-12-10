using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.PluginInstallations.Events;
using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;
using Dara.Modules.Plugins.Domain.Subscribers;
using static Dara.Modules.Plugins.UnitTests.PluginSamples;

namespace Dara.Modules.Plugins.UnitTests.PluginInstallations;

public class PluginInstallationTests
{
    private static readonly MethodSignature Delete = Method("Files", "Delete", Parameter("path"), Parameter("count", Integer with { Minimum = 1 }));

    private readonly Plugin _plugin;
    private readonly PluginInstallation _installation;

    public PluginInstallationTests()
    {
        _plugin = Sample(Contents('a', [SaveFile, Delete]),
        [
            Describe("Files.Save", "Saves a file", DescribeParameter("path", isConfigurable: true, isHidden: true)),
            Describe("Files.Delete", "Deletes files", DescribeParameter("count", isConfigurable: true))
        ]);
        _installation = PluginInstallation.Create(PluginSubscriber.Register(new ClientId(Guid.NewGuid()), User()), _plugin);
    }

    private void Confirm()
    {
        _installation.ConfirmInstalled(_plugin, _installation.TargetReleaseId, _plugin.FindRelease(_installation.TargetReleaseId)!.Hash);
    }

    [Fact]
    public void ConfirmationInstallsTheTarget()
    {
        Assert.Equal(InstallationStatus.Pending, _installation.Status);

        Confirm();

        Assert.Equal(InstallationStatus.Installed, _installation.Status);
        Assert.Equal(_installation.TargetReleaseId, _installation.InstalledReleaseId);
        Assert.Empty(_installation.Settings);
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

        Assert.Empty(_installation.DomainEvents);
    }

    [Fact]
    public void ConfirmationNeedsInstallationOfThePlugin()
    {
        var other = Sample(Contents('f'));

        Assert.Throws<ArgumentException>(() => _installation.ConfirmInstalled(other, other.CurrentReleaseId, Hash('f')));
    }

    [Fact]
    public void EveryChangeIsOneEvent()
    {
        Confirm();
        _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Save")]);

        Assert.Equal(3, _installation.DomainEvents.OfType<PluginInstallationChangedDomainEvent>().Count());
    }

    [Fact]
    public void UpdateKeepsTheInstalledReleaseUntilConfirmed()
    {
        Confirm();
        var first = _installation.InstalledReleaseId;
        _plugin.Upload(Contents('b'));

        _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId);

        Assert.Equal(InstallationStatus.Updating, _installation.Status);
        Assert.Equal(first, _installation.InstalledReleaseId);
    }

    [Fact]
    public void ConfirmedUpdateKeepsSettings()
    {
        Confirm();
        _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Save"), new DisableMethod("Files.Delete")]);
        _plugin.Upload(Contents('b', [SaveFile]));
        _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId);

        Confirm();

        Assert.Equal(InstallationStatus.Installed, _installation.Status);
        Assert.Equal(["Files.Save", "Files.Delete"], _installation.Settings.Select(s => s.MethodKey));
    }

    [Fact]
    public void UpdateRules()
    {
        AssertBroken<ReleaseMustDifferFromTargetRule>(() => _installation.ChangeTarget(_plugin, _installation.TargetReleaseId));
        AssertBroken<ReleaseMustBelongToPluginRule>(() => _installation.ChangeTarget(_plugin, new PluginReleaseId(Guid.NewGuid())));

        _plugin.Upload(Contents('b'));
        _plugin.Remove();

        AssertBroken<PluginMustNotBeRemovedRule>(() => _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId));
    }

    [Fact]
    public void FailureOfTargetKeepsTheInstalledRelease()
    {
        Confirm();
        var first = _installation.TargetReleaseId;
        _plugin.Upload(Contents('b'));
        _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId);

        AssertBroken<FailureMustConcernTargetRule>(() => _installation.ReportFailure(first, "late"));
        _installation.ReportFailure(_installation.TargetReleaseId, "missing dependency");

        Assert.Equal(InstallationStatus.Failed, _installation.Status);
        Assert.Equal("missing dependency", _installation.FailureReason);
        Assert.Equal(first, _installation.InstalledReleaseId);

        Confirm();
        Assert.Equal(InstallationStatus.Installed, _installation.Status);
        Assert.Null(_installation.FailureReason);
    }

    [Fact]
    public void SettingsMustFitTheTargetReleaseAndItsDocumentation()
    {
        _installation.ChangeSettings(_plugin, [new DefaultParameterValue("Files.Delete", "count", "5"), new FixedParameterValue("Files.Save", "path", "\"C:/docs\"")]);

        Assert.Equal(2, _installation.Settings.Count);
        AssertBroken<ValueMustMatchTypeRule>(() => _installation.ChangeSettings(_plugin, [new DefaultParameterValue("Files.Delete", "count", "0")]));
        AssertBroken<SettingMustMatchReleaseRule>(() => _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Load")]));
        AssertBroken<SettingMustMatchReleaseRule>(() => _installation.ChangeSettings(_plugin, [new FixedParameterValue("Files.Save", "size", "5")]));
        AssertBroken<ParameterMustBeConfigurableRule>(() => _installation.ChangeSettings(_plugin, [new FixedParameterValue("Files.Save", "content", "\"x\"")]));
        AssertBroken<ParameterMustBeConfigurableRule>(() => _installation.ChangeSettings(_plugin, [new DefaultParameterValue("Files.Save", "path", "\"x\"")]));
        AssertBroken<OneSettingPerTargetRule>(() => _installation.ChangeSettings(_plugin,
            [new DefaultParameterValue("Files.Delete", "count", "5"), new FixedParameterValue("Files.Delete", "count", "6")]));
        Assert.Equal(2, _installation.Settings.Count);
    }

    [Fact]
    public void RepublishRaisesTheChange()
    {
        _installation.ClearDomainEvents();

        _installation.Republish();

        Assert.IsType<PluginInstallationChangedDomainEvent>(Assert.Single(_installation.DomainEvents));
    }
}
