namespace Dara.Contracts.Authorization.Values;

// the api grants a relation only when its resource has this permission, e.g. grant_plugin_reader
public static class GrantPermissions
{
    public static string Of(string resourceType, string relation) => $"grant_{resourceType}_{relation}";
}
