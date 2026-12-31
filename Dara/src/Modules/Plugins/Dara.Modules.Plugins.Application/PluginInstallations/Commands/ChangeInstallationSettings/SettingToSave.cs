using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationSettings;

// the kind is the text InstallationSettingDto has; disable_method has neither a parameter nor a value
public record SettingToSave(string Kind, string? MethodKey, string? ParameterName, string? ValueJson)
{
    internal InstallationSetting ToSetting()
    {
        return Kind switch
        {
            InstallationSettingKind.DisableMethod => new DisableMethod(Required(MethodKey)),
            InstallationSettingKind.DefaultParameterValue => new DefaultParameterValue(Required(MethodKey), Required(ParameterName), ValueJson ?? throw Incomplete()),
            InstallationSettingKind.FixedParameterValue => new FixedParameterValue(Required(MethodKey), Required(ParameterName), ValueJson ?? throw Incomplete()),
            _ => throw new UnknownSettingKindException(Kind)
        };
    }

    private string Required(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? throw Incomplete() : text;
    }

    private IncompleteSettingException Incomplete()
    {
        return new IncompleteSettingException(Kind, MethodKey);
    }
}
