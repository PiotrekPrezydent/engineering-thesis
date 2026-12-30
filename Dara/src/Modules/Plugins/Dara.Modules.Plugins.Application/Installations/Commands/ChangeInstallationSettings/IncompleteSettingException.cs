namespace Dara.Modules.Plugins.Application.Installations.Commands.ChangeInstallationSettings;

public class IncompleteSettingException : Exception
{
    public IncompleteSettingException(string kind, string? methodKey)
        : base($"the setting '{kind}' of the method '{methodKey}' needs the method, and a value setting its parameter and value") { }
}
