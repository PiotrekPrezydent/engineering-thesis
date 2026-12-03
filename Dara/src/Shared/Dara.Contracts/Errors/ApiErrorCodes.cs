namespace Dara.Contracts.Errors;

// the "code" field of the problem details of a refused request of the endpoints of groups, agent runs, agent settings
// and plugins; a broken rule also names the rule in the "rule" field
public static class ApiErrorCodes
{
    // 400, the detail says which rule
    public const string RuleBroken = Auth.AuthErrorCodes.RuleBroken;
    // 403, the rule of the module refuses the caller (not a member, not the owner, not the author, a wrong join code)
    public const string Forbidden = "forbidden";
    // 404, no such resource, or one the caller may not see
    public const string NotFound = "not_found";
    // 409, the state of the resource takes no such change (already a member, already enabled, plan decided)
    public const string Conflict = "conflict";
    // 400, an uploaded plugin file the server cannot map; the "problems" field lists what is wrong with it
    public const string PluginRejected = "plugin_rejected";
    // 413, an uploaded file above the limit of the server; the detail names the limit
    public const string FileTooLarge = "file_too_large";
    // 503, the file storage server of plugin files cannot be reached or failed; the upload or download can be tried again
    public const string FileStorageUnavailable = "file_storage_unavailable";
    // 502, the plugin file on the file storage server differs from the release in the database
    public const string PluginFileMismatch = "plugin_file_mismatch";
}
