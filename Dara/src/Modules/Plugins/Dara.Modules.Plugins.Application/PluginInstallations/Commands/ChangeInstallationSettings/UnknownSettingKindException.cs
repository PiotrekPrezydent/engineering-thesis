namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationSettings;

public class UnknownSettingKindException : Exception
{
    public UnknownSettingKindException(string kind) : base($"'{kind}' is not a kind of an installation setting") { }
}
