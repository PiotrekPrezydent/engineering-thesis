using Dara.Api.Problems;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Application.Installations.Commands.InstallPlugin;
using Dara.Modules.Plugins.Application.Releases;
using Dara.Modules.Plugins.Domain.FileStorageServers.Rules;
using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Modules.Plugins.Domain.Subscribers.Rules;
using Dara.Modules.Plugins.Infrastructure.PluginInstallations;
using Dara.Modules.Plugins.Infrastructure.Plugins;

namespace Dara.Api.Modules.Plugins;

// the broken rules and exceptions of the plugins module with their own answer; the rules of format, of the values of
// settings (type, configurable, hidden parameter) and of the documentation stay 400 rule_broken
public static class PluginsProblems
{
    public static ProblemMap Add(ProblemMap map)
    {
        return map
            .Exception<UnknownFileStorageTypeException>(StatusCodes.Status400BadRequest, PluginsErrorCodes.UnknownStorageType)
            .Exception<PluginAssemblyRejectedException>(StatusCodes.Status400BadRequest, PluginsErrorCodes.PluginRejected,
                e => new Dictionary<string, object?> { [ProblemFields.Problems] = e.Problems })
            .Rule<PluginNameMustBeUniqueOnServerRule>(StatusCodes.Status409Conflict, PluginsErrorCodes.PluginNameTaken)
            .Rule<ReleaseMustDifferFromEarlierRule>(StatusCodes.Status409Conflict, PluginsErrorCodes.ReleaseExists)
            .Rule<ServerWithPluginsCannotBeRemovedRule>(StatusCodes.Status409Conflict, PluginsErrorCodes.StorageServerInUse)
            .Rule<DefaultServerCannotBeRemovedRule>(StatusCodes.Status409Conflict, PluginsErrorCodes.DefaultStorageServer)
            .Rule<StorageServerMustNotBeScannedRecentlyRule>(StatusCodes.Status409Conflict, PluginsErrorCodes.StorageServerScannedRecently)
            // removed softly looks like never there
            .Rule<StorageServerMustNotBeRemovedRule>(StatusCodes.Status404NotFound, CommonErrorCodes.NotFound)
            .Rule<PluginMustNotBeRemovedRule>(StatusCodes.Status404NotFound, CommonErrorCodes.NotFound)
            .Rule<TargetMustChangeRule>(StatusCodes.Status409Conflict, CommonErrorCodes.Conflict)
            .Rule<SubscriberMustNotBeRevokedRule>(StatusCodes.Status409Conflict, PluginsErrorCodes.ClientCannotHostPlugins)
            .Rule<SubscriberMustHostPluginsRule>(StatusCodes.Status409Conflict, PluginsErrorCodes.ClientCannotHostPlugins)
            .Exception<ClientNotYetRegisteredException>(StatusCodes.Status409Conflict, PluginsErrorCodes.ClientNotReady)
            .Exception<PluginAlreadyInstalledException>(StatusCodes.Status409Conflict, PluginsErrorCodes.PluginAlreadyInstalled)
            // two parallel installs of the same plugin: the second one stops on the unique index
            .UniqueIndex(PluginInstallationEntityTypeConfiguration.OnePluginPerSubscriberIndex, PluginsErrorCodes.PluginAlreadyInstalled)
            // two parallel adds of plugins with one name: the second one stops on the unique index
            .UniqueIndex(PluginEntityTypeConfiguration.OneNamePerOwnerOnServerIndex, PluginsErrorCodes.PluginNameTaken)
            .Exception<ReleaseFileMismatchException>(StatusCodes.Status502BadGateway, PluginsErrorCodes.PluginFileMismatch)
            .Exception<FileTooLargeForStorageException>(StatusCodes.Status413PayloadTooLarge, PluginsErrorCodes.FileTooLarge)
            .Exception<FileStorageUnavailableException>(StatusCodes.Status503ServiceUnavailable, PluginsErrorCodes.FileStorageUnavailable);
    }
}
