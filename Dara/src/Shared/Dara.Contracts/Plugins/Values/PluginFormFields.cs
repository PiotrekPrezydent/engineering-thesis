namespace Dara.Contracts.Plugins.Values;

// fields of the multipart form that uploads a plugin; a release takes only File and Documentation
public static class PluginFormFields
{
    // without it the plugin goes to the default storage server
    public const string ServerId = "serverId";
    public const string Name = "name";
    public const string Description = "description";
    public const string File = "file";
    // optional, the json of ChangeDocumentationRequest
    public const string Documentation = "documentation";
}
