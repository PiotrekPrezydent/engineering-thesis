namespace Dara.Contracts.Plugins.Routes;

// the plugin installations of the caller: the panel manages them, the device reads the manifest and reports back
public static class InstallationRoutes
{
    public const string Prefix = "/plugin-installations";

    public const string Installations = Prefix;

    public const string ManifestTemplate = "/manifest";
    public const string Manifest = Prefix + ManifestTemplate;

    public const string InstallationTemplate = "/{installationId:guid}";
    public static string Installation(Guid installationId) => $"{Prefix}/{installationId}";

    public const string SettingsTemplate = InstallationTemplate + "/settings";
    public static string Settings(Guid installationId) => $"{Installation(installationId)}/settings";

    public const string ConfirmTemplate = InstallationTemplate + "/confirm";
    public static string Confirm(Guid installationId) => $"{Installation(installationId)}/confirm";

    public const string FailureTemplate = InstallationTemplate + "/failure";
    public static string Failure(Guid installationId) => $"{Installation(installationId)}/failure";
}
