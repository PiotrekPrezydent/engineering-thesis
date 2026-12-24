using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Types;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Domain.Types;
using ContractProperty = Dara.Contracts.Types.PropertyDescription;

namespace Dara.Api.Modules.Plugins.Mapping;

// plugins with their releases and methods; the types of the parameters become json schema nodes of the contract
public static class PluginResponses
{
    public static PluginSummaryResponse ToResponse(this PluginSummaryDto plugin)
    {
        return new PluginSummaryResponse(plugin.Id, plugin.ServerId, plugin.ServerName, plugin.OwnerId, plugin.Name, plugin.Description,
            plugin.CurrentReleaseId, plugin.CurrentReleaseUploadedAt, plugin.IsInstalled);
    }

    public static PluginDetailsResponse ToResponse(this PluginDetailsDto plugin)
    {
        return new PluginDetailsResponse(plugin.Id, plugin.ServerId, plugin.OwnerId, plugin.Name, plugin.Description, plugin.IsRemoved,
            plugin.CurrentReleaseId, plugin.Releases.Select(r => r.ToResponse()).ToList(), plugin.Methods.Select(m => m.ToResponse()).ToList());
    }

    public static ReleaseResponse ToResponse(this ReleaseDto release)
    {
        return new ReleaseResponse(release.Id, release.Hash, release.UploadedAt, release.DocumentationId);
    }

    public static MethodResponse ToResponse(this MethodDto method)
    {
        return new MethodResponse(method.MethodKey, method.TypeFullName, method.Name, method.Description,
            method.Parameters.Select(p => p.ToResponse()).ToList(), method.Returns?.ToDescription());
    }

    public static ParameterResponse ToResponse(this ParameterDto parameter)
    {
        return new ParameterResponse(parameter.Name, parameter.Type.ToDescription(), parameter.IsRequired, parameter.DefaultJson,
            parameter.Description, parameter.IsConfigurable, parameter.IsHidden);
    }

    // the constraints the module knows, every other keyword stays out
    public static TypeDescription ToDescription(this TypeDescriptor type)
    {
        return type switch
        {
            StringType s => new TypeDescription(TypeKind.String, s.IsNullable, Format: s.Format, Pattern: s.Pattern, MinLength: s.MinLength,
                MaxLength: s.MaxLength, Enum: s.Enum),
            IntegerType i => new TypeDescription(TypeKind.Integer, i.IsNullable, Minimum: i.Minimum, Maximum: i.Maximum),
            NumberType n => new TypeDescription(TypeKind.Number, n.IsNullable, Minimum: n.Minimum, Maximum: n.Maximum),
            BooleanType b => new TypeDescription(TypeKind.Boolean, b.IsNullable),
            ArrayType a => new TypeDescription(TypeKind.Array, a.IsNullable, MinItems: a.MinItems, MaxItems: a.MaxItems,
                Items: a.Items.ToDescription()),
            ObjectType o => new TypeDescription(TypeKind.Object, o.IsNullable,
                Properties: o.Properties.Select(p => new ContractProperty(p.Name, p.Type.ToDescription(), p.IsRequired)).ToList(),
                AdditionalProperties: o.AdditionalProperties?.ToDescription()),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "type has no json kind")
        };
    }
}
