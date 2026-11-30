namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations;

// computed from the target, the confirmed release and the last failure, never stored
public enum InstallationStatus
{
    // nothing confirmed yet
    Pending,

    // the confirmed release is the target
    Installed,

    // the target changed, functions of the confirmed release keep working
    Updating,

    // the client reported a failure of the target
    Failed
}
