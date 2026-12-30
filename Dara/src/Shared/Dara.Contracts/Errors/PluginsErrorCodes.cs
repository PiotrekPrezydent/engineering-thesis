namespace Dara.Contracts.Errors;

// the "code" of a refused request about storage servers, plugins, their files and installations
public static class PluginsErrorCodes
{
    // 400, the server supports no storage of this type
    public const string UnknownStorageType = "unknown_storage_type";
    // 409, the storage server still has plugins
    public const string StorageServerInUse = "storage_server_in_use";
    // 409, the default storage server cannot be removed
    public const string DefaultStorageServer = "default_storage_server";
    // 409, the storage server was scanned a moment ago
    public const string StorageServerScannedRecently = "storage_server_scanned_recently";

    // 400, the uploaded file is not a valid plugin, the "problems" field lists what is wrong with it
    public const string PluginRejected = "plugin_rejected";
    // 413, the uploaded file is above the limit of the server
    public const string FileTooLarge = "file_too_large";
    // 409, the storage server already has a plugin of this name
    public const string PluginNameTaken = "plugin_name_taken";
    // 409, the plugin already has a release with the same file
    public const string ReleaseExists = "release_exists";

    // 502, the file on the storage server differs from the release
    public const string PluginFileMismatch = "plugin_file_mismatch";
    // 503, the storage server failed or cannot be reached, the request can be tried again
    public const string FileStorageUnavailable = "file_storage_unavailable";

    // 409, only a client of the kind PluginHost installs plugins
    public const string ClientCannotHostPlugins = "client_cannot_host_plugins";
    // 409, plugins do not know the client of the request yet; it registered a moment ago, the request can be tried again
    public const string ClientNotReady = "client_not_ready";
    // 409, the client already has this plugin
    public const string PluginAlreadyInstalled = "plugin_already_installed";

    // 400, the kind of an installation setting is not one of InstallationSettingKinds
    public const string InvalidSettingKind = "invalid_setting_kind";
}
