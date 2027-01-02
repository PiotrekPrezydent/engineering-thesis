using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.PluginInstallations.Events;
using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;
using Dara.Modules.Plugins.Domain.Subscribers;
using static Dara.Modules.Plugins.UnitTests.PluginSamples;
using static Dara.Testing.BusinessRuleAssert;
using static Dara.Testing.TestTime;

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
        _installation = PluginInstallation.Create(PluginSubscriber.Register(new ClientId(Guid.NewGuid()), User(), hostsPlugins: true), _plugin);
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

    public enum Change { Confirmation, Failure, Release, Documentation, Settings, Removal }

    // the handler of the event publishes the whole state, a change without it would never reach the model nor the client
    [Theory]
    [InlineData(Change.Confirmation)]
    [InlineData(Change.Failure)]
    [InlineData(Change.Release)]
    [InlineData(Change.Documentation)]
    [InlineData(Change.Settings)]
    [InlineData(Change.Removal)]
    public void EveryChangeIsAnnouncedOnce(Change change)
    {
        if (change == Change.Release)
            _plugin.Upload(Contents('b'));
        if (change == Change.Documentation)
            _plugin.ChangeDocumentation([], Now);
        _installation.ClearDomainEvents();

        switch (change)
        {
            case Change.Confirmation:
                Confirm();
                break;
            case Change.Failure:
                _installation.ReportFailure(_installation.TargetReleaseId, "no disk space");
                break;
            case Change.Release or Change.Documentation:
                _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId, _plugin.CurrentDocumentationId);
                break;
            case Change.Settings:
                _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Save")]);
                break;
            case Change.Removal:
                _installation.Remove();
                break;
        }

        AssertAnnouncedOnce();
    }

    [Fact]
    public void NewInstallationIsAnnouncedOnce()
    {
        AssertAnnouncedOnce();
    }

    // the client reports a failure after every try and the panel sends all the settings each time
    [Fact]
    public void SameFailureOrSettingsAreNoChange()
    {
        _installation.ReportFailure(_installation.TargetReleaseId, "no disk space");
        _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Save"), new DisableMethod("Files.Delete")]);
        _installation.ClearDomainEvents();

        _installation.ReportFailure(_installation.TargetReleaseId, " no disk space ");
        _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Delete"), new DisableMethod("Files.Save")]);

        Assert.Empty(_installation.DomainEvents);

        _installation.ReportFailure(_installation.TargetReleaseId, "missing dependency");
        AssertAnnouncedOnce();

        _installation.ClearDomainEvents();
        _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Delete")]);
        AssertAnnouncedOnce();
        Assert.Equal("Files.Delete", Assert.Single(_installation.Settings).MethodKey);
    }

    private void AssertAnnouncedOnce()
    {
        var changed = Assert.Single(_installation.DomainEvents.OfType<PluginInstallationChangedDomainEvent>());
        Assert.Equal((_installation.Id, _installation.SubscriberId), (changed.InstallationId, changed.SubscriberId));
    }

    [Fact]
    public void UpdateKeepsTheInstalledReleaseUntilConfirmed()
    {
        Confirm();
        var first = _installation.InstalledReleaseId;
        _plugin.Upload(Contents('b'));

        _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId, _plugin.CurrentDocumentationId);

        Assert.Equal(InstallationStatus.Updating, _installation.Status);
        Assert.Equal(first, _installation.InstalledReleaseId);
    }

    [Fact]
    public void ConfirmedUpdateKeepsSettings()
    {
        Confirm();
        _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Save"), new DisableMethod("Files.Delete")]);
        _plugin.Upload(Contents('b', [SaveFile]));
        _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId, _plugin.CurrentDocumentationId);

        Confirm();

        Assert.Equal(InstallationStatus.Installed, _installation.Status);
        Assert.Equal(["Files.Save", "Files.Delete"], _installation.Settings.Select(s => s.MethodKey));
    }

    // a limit of a method must not disappear because the user changed something else, and it goes away when the user removes it
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SavedSettingThatStoppedFittingStaysUntilItIsRemoved(bool confirmed)
    {
        var limit = new FixedParameterValue("Files.Delete", "count", "5");
        UpdateWithout(limit, confirmed);

        _installation.ChangeSettings(_plugin, [limit, new DisableMethod("Files.Save")]);
        Assert.Equal([limit, new DisableMethod("Files.Save")], _installation.Settings);

        _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Save")]);
        Assert.Equal([new DisableMethod("Files.Save")], _installation.Settings);
    }

    // the device still runs the old release, also after a failed update
    [Fact]
    public void NewSettingMayFitOnlyTheRunningReleaseUntilTheUpdateIsConfirmed()
    {
        var limit = new FixedParameterValue("Files.Delete", "count", "5");
        UpdateWithout(limit, confirmed: false);
        _installation.ReportFailure(_installation.TargetReleaseId, "no disk space");

        _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Delete")]);
        Assert.Equal([new DisableMethod("Files.Delete")], _installation.Settings);
        AssertBroken<SettingMustMatchReleaseRule>(() => _installation.ChangeSettings(_plugin, [limit with { ValueJson = "0" }]));

        _installation.ChangeSettings(_plugin, []);
        Confirm();
        AssertBroken<SettingMustMatchReleaseRule>(() => _installation.ChangeSettings(_plugin, [new DisableMethod("Files.Delete")]));
    }

    // the next release has no Files.Delete
    private void UpdateWithout(InstallationSetting setting, bool confirmed)
    {
        Confirm();
        _installation.ChangeSettings(_plugin, [setting]);
        _plugin.Upload(Contents('b', [SaveFile]));
        _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId, _plugin.CurrentDocumentationId);
        if (confirmed)
            Confirm();
    }

    // the value the user gives for the new release replaces the one that fits only the old release
    [Fact]
    public void NewValueOfAParameterReplacesTheOneOfTheRunningRelease()
    {
        Confirm();
        _installation.ChangeSettings(_plugin, [new FixedParameterValue("Files.Delete", "count", "5")]);
        var delete = Method("Files", "Delete", Parameter("path"), Parameter("count", Integer with { Minimum = 10 }));
        _plugin.Upload(Contents('b', [SaveFile, delete]));
        _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId, _plugin.CurrentDocumentationId);

        _installation.ChangeSettings(_plugin, [new FixedParameterValue("Files.Delete", "count", "20")]);

        Assert.Equal([new FixedParameterValue("Files.Delete", "count", "20")], _installation.Settings);
    }

    // code and descriptions of another account come only after its user agreed to them
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangesOfTheAuthorReachByThemselvesOnlyClientsOfTheSameAccount(bool sameAccount)
    {
        var subscriber = PluginSubscriber.Register(new ClientId(Guid.NewGuid()), sameAccount ? _plugin.OwnerId : User(), hostsPlugins: true);
        var installation = PluginInstallation.Create(subscriber, _plugin);
        var accepted = (installation.TargetReleaseId, installation.TargetDocumentationId);

        _plugin.Upload(Contents('b', [SaveFile]));
        installation.FollowRelease(_plugin, subscriber, _plugin.CurrentReleaseId);
        Assert.Equal(sameAccount ? (_plugin.CurrentReleaseId, _plugin.CurrentDocumentationId) : accepted,
            (installation.TargetReleaseId, installation.TargetDocumentationId));

        _plugin.ChangeDocumentation([Describe("Files.Save", "Other words")], Now);
        installation.FollowDocumentation(_plugin, subscriber);
        Assert.Equal(sameAccount ? _plugin.CurrentDocumentationId : accepted.TargetDocumentationId, installation.TargetDocumentationId);
    }

    // the command of an older release may run again after the one of a newer release
    [Fact]
    public void OlderReleaseThatComesLateDoesNotMoveTheTargetBack()
    {
        var subscriber = PluginSubscriber.Register(new ClientId(Guid.NewGuid()), _plugin.OwnerId, hostsPlugins: true);
        var installation = PluginInstallation.Create(subscriber, _plugin);
        var older = _plugin.CurrentReleaseId;
        _plugin.Upload(Contents('b'));
        installation.FollowRelease(_plugin, subscriber, _plugin.CurrentReleaseId);

        installation.FollowRelease(_plugin, subscriber, older);

        Assert.Equal(_plugin.CurrentReleaseId, installation.TargetReleaseId);
    }

    // the user went back to it by hand
    [Fact]
    public void NewDescriptionsDoNotMoveAnInstallationFromAnOlderRelease()
    {
        var subscriber = PluginSubscriber.Register(new ClientId(Guid.NewGuid()), _plugin.OwnerId, hostsPlugins: true);
        var installation = PluginInstallation.Create(subscriber, _plugin);
        var older = (installation.TargetReleaseId, installation.TargetDocumentationId);
        _plugin.Upload(Contents('b'));

        _plugin.ChangeDocumentation([Describe("Files.Save", "Other words")], Now);
        installation.FollowDocumentation(_plugin, subscriber);

        Assert.Equal(older, (installation.TargetReleaseId, installation.TargetDocumentationId));
    }

    [Fact]
    public void RemovedPluginCannotBeInstalled()
    {
        var subscriber = PluginSubscriber.Register(new ClientId(Guid.NewGuid()), User(), hostsPlugins: true);
        _plugin.Remove();

        AssertBroken<PluginMustNotBeRemovedRule>(() => PluginInstallation.Create(subscriber, _plugin));
    }

    [Fact]
    public void ReleaseTheInstallationAlreadyWaitsForIsNoNewTarget()
    {
        AssertTargetRefused<TargetMustChangeRule>(_installation.TargetReleaseId, _installation.TargetDocumentationId);
    }

    [Fact]
    public void ReleaseOfAnotherPluginCannotBeTheTarget()
    {
        var other = Sample(Contents('f'));

        AssertTargetRefused<ReleaseMustBelongToPluginRule>(other.CurrentReleaseId, other.CurrentDocumentationId);
    }

    [Fact]
    public void RemovedPluginGivesNoNewTarget()
    {
        _plugin.Upload(Contents('b'));
        _plugin.Remove();

        AssertTargetRefused<PluginMustNotBeRemovedRule>(_plugin.CurrentReleaseId, _plugin.CurrentDocumentationId);
    }

    private void AssertTargetRefused<TRule>(PluginReleaseId releaseId, PluginDocumentationId documentationId) where TRule : IBusinessRule
    {
        var before = (_installation.TargetReleaseId, _installation.TargetDocumentationId, _installation.Status);
        _installation.ClearDomainEvents();

        AssertBroken<TRule>(() => _installation.ChangeTarget(_plugin, releaseId, documentationId));

        Assert.Equal(before, (_installation.TargetReleaseId, _installation.TargetDocumentationId, _installation.Status));
        Assert.Empty(_installation.DomainEvents);
    }

    [Fact]
    public void FailureOfTargetKeepsTheInstalledRelease()
    {
        Confirm();
        var first = _installation.TargetReleaseId;
        _plugin.Upload(Contents('b'));
        _installation.ChangeTarget(_plugin, _plugin.CurrentReleaseId, _plugin.CurrentDocumentationId);

        AssertBroken<FailureMustConcernTargetRule>(() => _installation.ReportFailure(first, "late"));
        _installation.ReportFailure(_installation.TargetReleaseId, "missing dependency");

        Assert.Equal(InstallationStatus.Failed, _installation.Status);
        Assert.Equal("missing dependency", _installation.FailureReason);
        Assert.Equal((first, false), (_installation.InstalledReleaseId, _installation.IsInstalledReleaseBroken));

        Confirm();
        Assert.Equal(InstallationStatus.Installed, _installation.Status);
        Assert.Null(_installation.FailureReason);
    }

    // a file of the release is gone from the device: nothing runs until it loads again
    [Fact]
    public void ConfirmedReleaseThatDoesNotLoadAnyMoreIsBrokenUntilTheNextConfirmation()
    {
        Confirm();
        Assert.False(_installation.IsInstalledReleaseBroken);

        _installation.ReportFailure(_installation.TargetReleaseId, "missing dependency");
        Assert.Equal((InstallationStatus.Failed, true), (_installation.Status, _installation.IsInstalledReleaseBroken));

        Confirm();
        Assert.Equal((InstallationStatus.Installed, false), (_installation.Status, _installation.IsInstalledReleaseBroken));
    }

    // the file is still the one that did not load
    [Fact]
    public void FailedInstallationStaysFailedWithOtherDescriptions()
    {
        _installation.ReportFailure(_installation.TargetReleaseId, "missing dependency");
        _plugin.ChangeDocumentation([Describe("Files.Save", "Other words")], Now);

        _installation.ChangeTarget(_plugin, _installation.TargetReleaseId, _plugin.CurrentDocumentationId);

        Assert.Equal((InstallationStatus.Failed, "missing dependency"), (_installation.Status, _installation.FailureReason));
        Assert.Equal(_plugin.CurrentDocumentationId, _installation.TargetDocumentationId);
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
}
