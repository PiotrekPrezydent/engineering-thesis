namespace Dara.Contracts.Authorization.Values;

// the permissions of a storage server that a client program asks for
public static class StorageServerPermissions
{
    public const string Change = "change_storage_server";
    public const string Remove = "remove_storage_server";
    public const string StorePlugin = "store_plugin";
}
