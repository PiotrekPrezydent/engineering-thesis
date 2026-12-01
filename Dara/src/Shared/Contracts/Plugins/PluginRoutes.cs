namespace Dara.Shared.Contracts.Plugins;

// the panel works under /account/plugins (collections, plugins) and on a client of the account; the client device uses
// /clients/current/plugins. Names of functions and parameters are path segments
public static class PluginRoutes
{
    public const string Account = "/account/plugins";
    public const string Collections = Account + "/collections";
    public const string CurrentClientPlugins = "/clients/current/plugins";

    public static string Collection(Guid collectionId) => $"{Collections}/{collectionId}";
    public static string SubscribeCollection(Guid collectionId) => $"{Collection(collectionId)}/subscribe";
    public static string UnsubscribeCollection(Guid collectionId) => $"{Collection(collectionId)}/unsubscribe";
    public static string CollectionPlugins(Guid collectionId) => $"{Collection(collectionId)}/plugins";

    public static string Plugin(Guid pluginId) => $"{Account}/{pluginId}";
    public static string Releases(Guid pluginId) => $"{Plugin(pluginId)}/releases";
    public static string PluginAutoUpdate(Guid pluginId) => $"{Plugin(pluginId)}/auto-update";
    public static string FunctionDescription(Guid pluginId, string functionName) => $"{Plugin(pluginId)}/functions/{Uri.EscapeDataString(functionName)}/description";
    public static string ParameterDescription(Guid pluginId, string functionName, string parameterName) =>
        $"{Parameter(pluginId, functionName, parameterName)}/description";
    public static string ParameterBinding(Guid pluginId, string functionName, string parameterName) =>
        $"{Parameter(pluginId, functionName, parameterName)}/binding";
    public static string Variables(Guid pluginId) => $"{Plugin(pluginId)}/variables";
    public static string Variable(Guid pluginId, Guid variableId) => $"{Variables(pluginId)}/{variableId}";

    public static string ClientPlugins(Guid clientId) => $"{Auth.AuthRoutes.AccountClientsGroup}/{clientId}/plugins";
    public static string AvailablePlugins(Guid clientId) => $"{ClientPlugins(clientId)}/available";
    public static string ClientPlugin(Guid clientId, Guid pluginId) => $"{ClientPlugins(clientId)}/{pluginId}";

    public static string Installation(Guid clientId, Guid installationId) => $"{Auth.AuthRoutes.AccountClientsGroup}/{clientId}/installations/{installationId}";
    public static string EnableInstallation(Guid clientId, Guid installationId) => $"{Installation(clientId, installationId)}/enable";
    public static string DisableInstallation(Guid clientId, Guid installationId) => $"{Installation(clientId, installationId)}/disable";
    public static string EnableInstallationFunction(Guid clientId, Guid installationId, string functionName) =>
        $"{Installation(clientId, installationId)}/functions/{Uri.EscapeDataString(functionName)}/enable";
    public static string DisableInstallationFunction(Guid clientId, Guid installationId, string functionName) =>
        $"{Installation(clientId, installationId)}/functions/{Uri.EscapeDataString(functionName)}/disable";
    public static string InstallationVariable(Guid clientId, Guid installationId, Guid variableId) =>
        $"{Installation(clientId, installationId)}/variables/{variableId}";
    public static string InstallationAutoUpdate(Guid clientId, Guid installationId) => $"{Installation(clientId, installationId)}/auto-update";
    public static string UpdateInstallation(Guid clientId, Guid installationId) => $"{Installation(clientId, installationId)}/update";

    // the client device: the file of its target release by hash, then a confirmation or a failure of an installation
    public static string ClientFile(string hash) => $"{CurrentClientPlugins}/files/{hash}";
    public static string ConfirmInstalled(Guid installationId) => $"{CurrentClientPlugins}/installations/{installationId}/confirm";
    public static string ReportFailure(Guid installationId) => $"{CurrentClientPlugins}/installations/{installationId}/failure";

    private static string Parameter(Guid pluginId, string functionName, string parameterName) =>
        $"{Plugin(pluginId)}/functions/{Uri.EscapeDataString(functionName)}/parameters/{Uri.EscapeDataString(parameterName)}";
}
