using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Plugins.Infrastructure.AccessControl;

// valid only merged with the schema of identity, which has the accounts
public sealed class PluginsAccessSchema : IModuleAccessSchema
{
    public AccessSchema Schema => AccessSchema.Of(
        SubscriberAccess.Definition,
        StorageServerAccess.Definition,
        PluginAccess.Definition,
        PluginInstallationAccess.Definition);
}
