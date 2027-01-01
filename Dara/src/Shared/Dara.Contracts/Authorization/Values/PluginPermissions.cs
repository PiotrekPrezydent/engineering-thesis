namespace Dara.Contracts.Authorization.Values;

// the permissions of a plugin that a client program asks for
public static class PluginPermissions
{
    public const string Change = "change_plugin";
    public const string ChangeDocumentation = "change_plugin_documentation";
    public const string PublishRelease = "publish_plugin_release";
    public const string Remove = "remove_plugin";
}
