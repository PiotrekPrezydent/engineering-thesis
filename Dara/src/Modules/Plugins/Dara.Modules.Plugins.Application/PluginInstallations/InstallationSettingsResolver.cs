using Dara.Modules.Plugins.Application.PluginInstallations.Queries.Dtos;
using Dara.Modules.Plugins.Application.Types;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.PluginInstallations.Rules;
using Dara.Modules.Plugins.Domain.PluginInstallations.Settings;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;
using Dara.Modules.Plugins.Integration.Tools;

namespace Dara.Modules.Plugins.Application.PluginInstallations;

// puts the settings of an installation on the methods of its confirmed release, as the accepted documentation describes
// them; the model and the client get the same
// methods, the model without the values and the client with them
internal static class InstallationSettingsResolver
{
    public static List<ToolDto> GetTools(PluginInstallation installation, Plugin plugin)
    {
        return Resolve(installation, plugin).Select(ToTool).ToList();
    }

    public static List<ManifestMethodDto> GetManifestMethods(PluginInstallation installation, Plugin plugin)
    {
        return Resolve(installation, plugin).Select(ToManifestMethod).ToList();
    }

    // the same rules as for a new setting; a setting that does not fit stays stored and is not used
    public static bool Fits(InstallationSetting setting, PluginRelease release, PluginDocumentation documentation)
    {
        if (new SettingMustMatchReleaseRule(release, setting).IsBroken())
        {
            return false;
        }

        if (setting is not ParameterValueSetting value)
        {
            return true;
        }

        var type = release.FindMethod(value.MethodKey)!.FindParameter(value.ParameterName)!.Type;
        return !new ParameterMustBeConfigurableRule(documentation, value).IsBroken() && !new ValueMustMatchTypeRule(type, value.ValueJson).IsBroken();
    }

    // nothing before the first confirmation
    private static IEnumerable<ResolvedMethod> Resolve(PluginInstallation installation, Plugin plugin)
    {
        if (installation is not { InstalledReleaseId: { } releaseId, InstalledDocumentationId: { } documentationId })
        {
            return [];
        }

        var release = plugin.FindRelease(releaseId)!;
        var documentation = plugin.FindDocumentation(documentationId)!;
        return release.Methods
            .Select(m => Resolve(m, release, documentation, installation.Settings.Where(s => s.MethodKey == m.Key).ToList()))
            .OfType<ResolvedMethod>();
    }

    // null for a method nobody may call now
    private static ResolvedMethod? Resolve(MethodSignature method, PluginRelease release, PluginDocumentation documentation,
        IReadOnlyList<InstallationSetting> settings)
    {
        var values = settings.OfType<ParameterValueSetting>().ToLookup(s => Fits(s, release, documentation));

        // a fixed value that stopped fitting was a limit of the device, without it the method would run unlimited
        if (settings.OfType<DisableMethod>().Any() || values[false].OfType<FixedParameterValue>().Any())
        {
            return null;
        }

        var methodDocumentation = documentation.FindMethod(method.Key);
        var parameters = new List<ResolvedParameter>();
        foreach (var parameter in method.Parameters)
        {
            var parameterDocumentation = methodDocumentation?.FindParameter(parameter.Name);
            var setting = values[true].FirstOrDefault(s => s.ParameterName == parameter.Name);

            // the model never gives a hidden parameter, so without a setting the c# default is its value
            var isHidden = parameterDocumentation is { IsHidden: true };
            var fixedJson = (setting as FixedParameterValue)?.ValueJson ?? (isHidden ? parameter.DefaultJson : null);
            if (isHidden && fixedJson is null)
            {
                return null;
            }

            parameters.Add(new ResolvedParameter(
                parameter, parameterDocumentation?.Description ?? "", (setting as DefaultParameterValue)?.ValueJson, fixedJson));
        }

        return new ResolvedMethod(method, methodDocumentation?.Description ?? "", parameters);
    }

    private static ToolDto ToTool(ResolvedMethod method)
    {
        var parameters = method.Parameters
            .Where(p => p.FixedJson is null)
            .Select(p => new ToolParameterDto(
                p.Signature.Name,
                p.Description,
                TypeDtoMapper.ToDto(p.Signature.Type),
                p.Signature.IsRequired && p.DefaultJson is null,
                p.DefaultJson is null ? p.Signature.DefaultJson : null))
            .ToList();

        return new ToolDto(
            method.Signature.Key,
            method.Description,
            parameters,
            method.Signature.ReturnType is null ? null : TypeDtoMapper.ToDto(method.Signature.ReturnType));
    }

    private static ManifestMethodDto ToManifestMethod(ResolvedMethod method)
    {
        return new ManifestMethodDto(
            method.Signature.Key,
            method.Signature.TypeFullName,
            method.Signature.Name,
            method.Parameters.Where(p => p.DefaultJson is not null).Select(p => new ManifestValueDto(p.Signature.Name, p.DefaultJson!)).ToList(),
            method.Parameters.Where(p => p.FixedJson is not null).Select(p => new ManifestValueDto(p.Signature.Name, p.FixedJson!)).ToList());
    }

    private sealed record ResolvedMethod(MethodSignature Signature, string Description, IReadOnlyList<ResolvedParameter> Parameters);

    // values of the installation, at most one of them; without both the model gives the argument or the c# default applies
    private sealed record ResolvedParameter(ParameterSignature Signature, string Description, string? DefaultJson, string? FixedJson);
}
