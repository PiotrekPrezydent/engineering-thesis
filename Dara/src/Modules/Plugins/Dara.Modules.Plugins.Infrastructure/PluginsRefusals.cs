using Dara.BuildingBlocks.Infrastructure.Refusals;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationSettings;
using Dara.Modules.Plugins.Application.PluginInstallations.Commands.InstallPlugin;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;
using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Modules.Plugins.Domain.Subscribers.Rules;
using Dara.Modules.Plugins.Infrastructure.PluginInstallations;
using Dara.Modules.Plugins.Infrastructure.Plugins;

namespace Dara.Modules.Plugins.Infrastructure;

// the broken rules and exceptions of the plugins module with their own answer; the rules of format, of the values of
// settings (type, configurable, hidden parameter) and of the documentation stay rule_broken
public static class PluginsRefusals
{
    public static RefusalMap Add(RefusalMap map)
    {
        return map
            .Exception<UnknownFileStorageTypeException>(RefusalKind.Invalid, PluginsErrorCodes.UnknownStorageType)
            .Exception<PluginAssemblyRejectedException>(RefusalKind.Invalid, PluginsErrorCodes.PluginRejected,
                e => new Dictionary<string, object?> { [ProblemFields.Problems] = e.Problems })
            .Rule<PluginNameMustBeUniqueOnServerRule>(RefusalKind.Conflict, PluginsErrorCodes.PluginNameTaken)
            .Rule<ReleaseMustDifferFromEarlierRule>(RefusalKind.Conflict, PluginsErrorCodes.ReleaseExists)
            .Rule<ServerWithPluginsCannotBeRemovedRule>(RefusalKind.Conflict, PluginsErrorCodes.StorageServerInUse)
            .Rule<DefaultServerCannotBeRemovedRule>(RefusalKind.Conflict, PluginsErrorCodes.DefaultStorageServer)
            .Rule<StorageServerMustNotBeScannedRecentlyRule>(RefusalKind.Conflict, PluginsErrorCodes.StorageServerScannedRecently)
            // removed softly looks like never there
            .Rule<StorageServerMustNotBeRemovedRule>(RefusalKind.NotFound, CommonErrorCodes.NotFound)
            .Rule<PluginMustNotBeRemovedRule>(RefusalKind.NotFound, CommonErrorCodes.NotFound)
            .Rule<TargetMustChangeRule>(RefusalKind.Conflict, CommonErrorCodes.Conflict)
            .Rule<SubscriberMustNotBeRevokedRule>(RefusalKind.Conflict, PluginsErrorCodes.ClientCannotHostPlugins)
            .Rule<SubscriberMustHostPluginsRule>(RefusalKind.Conflict, PluginsErrorCodes.ClientCannotHostPlugins)
            .Exception<ClientNotYetRegisteredException>(RefusalKind.Conflict, PluginsErrorCodes.ClientNotReady)
            .Exception<PluginAlreadyInstalledException>(RefusalKind.Conflict, PluginsErrorCodes.PluginAlreadyInstalled)
            // two parallel installs of the same plugin: the second one stops on the unique index
            .UniqueIndex(PluginInstallationEntityTypeConfiguration.OnePluginPerSubscriberIndex, PluginsErrorCodes.PluginAlreadyInstalled)
            // two parallel adds of plugins with one name: the second one stops on the unique index
            .UniqueIndex(PluginEntityTypeConfiguration.OneNamePerOwnerOnServerIndex, PluginsErrorCodes.PluginNameTaken)
            .Exception<UnknownSettingKindException>(RefusalKind.Invalid, PluginsErrorCodes.InvalidSettingKind)
            .Exception<IncompleteSettingException>(RefusalKind.Invalid, CommonErrorCodes.RuleBroken)
            .Exception<ReleaseFileMismatchException>(RefusalKind.BadDependency, PluginsErrorCodes.PluginFileMismatch)
            .Exception<FileTooLargeForStorageException>(RefusalKind.TooLarge, PluginsErrorCodes.FileTooLarge)
            .Exception<FileStorageUnavailableException>(RefusalKind.DependencyUnavailable, PluginsErrorCodes.FileStorageUnavailable);
    }
}
