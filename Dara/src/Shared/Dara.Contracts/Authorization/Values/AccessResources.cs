namespace Dara.Contracts.Authorization.Values;

// the resource types and subjects of the access schema that a client program names itself
public static class AccessResources
{
    public const string User = "user";
    public const string Client = "client";
    public const string Group = "group";
    public const string AgentRun = "agent_run";
    public const string Plugin = "plugin";
    public const string StorageServer = "storage_server";
}
