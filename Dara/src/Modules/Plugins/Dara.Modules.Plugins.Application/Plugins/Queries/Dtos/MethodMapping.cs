using Dara.Modules.Plugins.Application.Types;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;

namespace Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;

// signatures come from the file, texts and flags from the documentation of the same release
internal static class MethodMapping
{
    public static List<MethodDto> ToMethodDtos(this PluginRelease release, PluginDocumentation documentation)
    {
        return release.Methods.Select(m => ToDto(m, documentation.FindMethod(m.Key))).ToList();
    }

    private static MethodDto ToDto(MethodSignature method, MethodDocumentation? documentation)
    {
        var parameters = method.Parameters.Select(p => ToDto(p, documentation?.FindParameter(p.Name))).ToList();
        return new MethodDto(method.Key, method.TypeFullName, method.Name, documentation?.Description, parameters,
            method.ReturnType is null ? null : TypeDtoMapper.ToDto(method.ReturnType));
    }

    private static ParameterDto ToDto(ParameterSignature parameter, ParameterDocumentation? documentation)
    {
        return new ParameterDto(
            parameter.Name,
            TypeDtoMapper.ToDto(parameter.Type),
            parameter.IsRequired,
            parameter.DefaultJson,
            documentation?.Description,
            documentation?.IsConfigurable ?? false,
            documentation?.IsHidden ?? false);
    }
}
