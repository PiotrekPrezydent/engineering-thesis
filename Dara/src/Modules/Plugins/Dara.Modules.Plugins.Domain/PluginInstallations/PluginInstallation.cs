using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations.Events;
using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Modules.Plugins.Domain.Subscribers;
using Dara.Modules.Plugins.Domain.Subscribers.Rules;

namespace Dara.Modules.Plugins.Domain.PluginInstallations;

// one plugin of one subscriber: wanted and confirmed release, each with the documentation the subscriber accepted, and the
// settings of the user; the descriptions and signatures themselves are read from the plugin
public class PluginInstallation : Entity, IAggregateRoot
{
    public const int MaxFailureReasonLength = 500;

    public PluginInstallationId Id { get; private set; }

    public PluginId PluginId { get; private set; }

    public ClientId SubscriberId { get; private set; }

    // set by the server, the client downloads and confirms it
    public PluginReleaseId TargetReleaseId { get; private set; }

    // what the target release says to the model; a later edit of the author does not change it
    public PluginDocumentationId TargetDocumentationId { get; private set; }

    // set when the client confirmed the file with a matching hash
    public PluginReleaseId? InstalledReleaseId { get; private set; }

    // the model and the client get the methods as this one describes them, set together with the installed release
    public PluginDocumentationId? InstalledDocumentationId { get; private set; }

    // last failure of the target release, cut to MaxFailureReasonLength, cleared by a confirmation or a new target
    public string? FailureReason { get; private set; }

    // without settings the model sees every method; one that stopped fitting after an update stays here and is not used
    public IReadOnlyList<InstallationSetting> Settings { get; private set; }

    public InstallationStatus Status => (InstalledReleaseId, FailureReason) switch
    {
        (_, not null) => InstallationStatus.Failed,
        (null, null) => InstallationStatus.Pending,
        _ when InstalledReleaseId == TargetReleaseId => InstallationStatus.Installed,
        _ => InstallationStatus.Updating
    };

    // the client could not load the release it confirmed before, so none of its methods runs
    public bool IsInstalledReleaseBroken => FailureReason is not null && InstalledReleaseId == TargetReleaseId;

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginInstallation() { }
#pragma warning restore CS8618

    private PluginInstallation(PluginSubscriber subscriber, Plugin plugin)
    {
        CheckRule(new SubscriberMustHostPluginsRule(subscriber.HostsPlugins));
        CheckRule(new SubscriberMustNotBeRevokedRule(subscriber.IsRevoked));
        CheckRule(new PluginMustNotBeRemovedRule(plugin.IsRemoved));

        Id = new PluginInstallationId(Guid.NewGuid());
        PluginId = plugin.Id;
        SubscriberId = subscriber.Id;
        TargetReleaseId = plugin.CurrentReleaseId;
        TargetDocumentationId = plugin.CurrentDocumentationId;
        Settings = [];

        AddDomainEvent(new PluginInstallationCreatedDomainEvent(Id, SubscriberId, PluginId));
        Changed();
    }

    // one plugin once per subscriber, a unique index keeps it
    public static PluginInstallation Create(PluginSubscriber subscriber, Plugin plugin)
    {
        return new PluginInstallation(subscriber, plugin);
    }

    // the model gets the methods of a release only after this, so it never sees methods the client lacks
    public void ConfirmInstalled(Plugin plugin, PluginReleaseId releaseId, string reportedHash)
    {
        CheckPlugin(plugin);
        CheckRule(new ConfirmedReleaseMustBeTargetRule(TargetReleaseId, releaseId));

        var release = plugin.FindRelease(releaseId)!;
        CheckRule(new ReportedHashMustMatchReleaseRule(release.Hash, reportedHash));

        // a client that lost the answer confirms again, that changes nothing
        if (Status == InstallationStatus.Installed)
        {
            return;
        }

        InstalledReleaseId = release.Id;
        InstalledDocumentationId = TargetDocumentationId;
        FailureReason = null;

        Changed();
    }

    // methods of the confirmed release keep working, unless the client cannot load that one any more
    public void ReportFailure(PluginReleaseId releaseId, string reason)
    {
        CheckRule(new FailureMustConcernTargetRule(TargetReleaseId, releaseId));

        var failure = string.IsNullOrWhiteSpace(reason) ? "unknown" : Shorten(reason.Trim());
        // the client reports the same failure again after every try
        if (failure == FailureReason)
            return;

        FailureReason = failure;

        Changed();
    }

    // the new release of an author goes by itself only to the clients of the same account, another account agrees to it with
    // ChangeTarget; every release has its own command, so one that comes after a newer one changes nothing
    public void FollowRelease(Plugin plugin, PluginSubscriber subscriber, PluginReleaseId releaseId)
    {
        if (!IsKeptByTheAuthor(plugin, subscriber) || releaseId != plugin.CurrentReleaseId || releaseId == TargetReleaseId)
            return;

        ChangeTarget(plugin, releaseId, plugin.CurrentDocumentationId);
    }

    // the descriptions go to the model, so another account agrees to them too; an installation on an older release was left
    // there by hand or waits for its own command
    public void FollowDocumentation(Plugin plugin, PluginSubscriber subscriber)
    {
        if (!IsKeptByTheAuthor(plugin, subscriber) || TargetReleaseId != plugin.CurrentReleaseId
            || TargetDocumentationId == plugin.CurrentDocumentationId)
            return;

        ChangeTarget(plugin, plugin.CurrentReleaseId, plugin.CurrentDocumentationId);
    }

    // a new release waits for the client, methods of the confirmed one keep working until then; another documentation of the
    // confirmed release has nothing to download, so it counts at once
    public void ChangeTarget(Plugin plugin, PluginReleaseId releaseId, PluginDocumentationId documentationId)
    {
        CheckPlugin(plugin);
        CheckRule(new PluginMustNotBeRemovedRule(plugin.IsRemoved));
        CheckRule(new ReleaseMustBelongToPluginRule(plugin, releaseId));
        CheckRule(new DocumentationMustBelongToReleaseRule(plugin, releaseId, documentationId));
        CheckRule(new TargetMustChangeRule(this, releaseId, documentationId));

        // a file that failed stays failed with other descriptions
        if (releaseId != TargetReleaseId)
        {
            FailureReason = null;
        }

        TargetReleaseId = releaseId;
        TargetDocumentationId = documentationId;
        if (InstalledReleaseId == releaseId)
        {
            InstalledDocumentationId = documentationId;
        }

        Changed();
    }

    // the whole list, every setting must fit the target release and what its documentation allows; the ones only the release
    // that still works needs stay until the target is confirmed
    public void ChangeSettings(Plugin plugin, IReadOnlyList<InstallationSetting> settings)
    {
        CheckPlugin(plugin);
        CheckRule(new OneSettingPerTargetRule(settings));

        var release = plugin.FindRelease(TargetReleaseId)!;
        var documentation = plugin.FindDocumentation(TargetDocumentationId)!;
        foreach (var setting in settings)
        {
            CheckRule(new SettingMustMatchReleaseRule(release, setting));

            if (setting is ParameterValueSetting value)
            {
                CheckRule(new ParameterMustBeConfigurableRule(documentation, value));
                CheckRule(new ValueMustMatchTypeRule(release.FindMethod(value.MethodKey)!.FindParameter(value.ParameterName)!.Type, value.ValueJson));
            }
        }

        var kept = GetSettingsOfInstalledRelease(release, documentation).Where(s => !settings.Any(n => HaveSameTarget(n, s)));
        var saved = settings.Concat(kept).ToList();
        if (saved.Count == Settings.Count && saved.All(Settings.Contains))
            return;

        Settings = saved;

        Changed();
    }

    // the user sees the methods of the target, so a list without these settings says nothing about them; without them a method
    // that was disabled or limited would work again during the update
    private IEnumerable<InstallationSetting> GetSettingsOfInstalledRelease(PluginRelease target, PluginDocumentation documentation)
    {
        return InstalledReleaseId is null || InstalledReleaseId == TargetReleaseId
            ? []
            : Settings.Where(s => !s.Fits(target, documentation));
    }

    private static bool HaveSameTarget(InstallationSetting first, InstallationSetting second)
    {
        return new OneSettingPerTargetRule([first, second]).IsBroken();
    }

    // the last state has no methods, the handler deletes the row in the same save
    public void Remove()
    {
        Changed();

        AddDomainEvent(new PluginInstallationRemovedDomainEvent(Id, SubscriberId, PluginId));
    }

    // the text comes from a device, half of a surrogate pair at the cut would be no text
    private static string Shorten(string reason)
    {
        if (reason.Length <= MaxFailureReasonLength)
        {
            return reason;
        }

        var length = char.IsHighSurrogate(reason[MaxFailureReasonLength - 1]) ? MaxFailureReasonLength - 1 : MaxFailureReasonLength;
        return reason[..length];
    }

    private static bool IsKeptByTheAuthor(Plugin plugin, PluginSubscriber subscriber)
    {
        return !plugin.IsRemoved && subscriber.UserId == plugin.OwnerId;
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
        AddDomainEvent(new PluginInstallationChangedDomainEvent(Id, SubscriberId));
    }
}
