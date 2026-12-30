namespace Dara.Contracts.Plugins.Values;

// the status of an installation, computed by the server; the list may grow, so a client also handles a status it does
// not know
public static class InstallationStatuses
{
    // nothing confirmed yet
    public const string Pending = "Pending";
    // the confirmed release is the target
    public const string Installed = "Installed";
    // the target changed, methods of the confirmed release keep working
    public const string Updating = "Updating";
    // the client reported a failure of the target
    public const string Failed = "Failed";
}
