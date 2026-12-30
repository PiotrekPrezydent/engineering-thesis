using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Types;
using Dara.Modules.Plugins.Application.Plugins.Queries.Dtos;
using Dara.Modules.Plugins.Integration.Types;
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
    public static TypeDescription ToDescription(this TypeDto type)
    {
        return new TypeDescription(KindOf(type.Kind), type.IsNullable, Format: type.Format, Pattern: type.Pattern, MinLength: type.MinLength,
            MaxLength: type.MaxLength, Minimum: type.Minimum, Maximum: type.Maximum, MinItems: type.MinItems, MaxItems: type.MaxItems,
            Enum: type.Enum, Items: type.Items?.ToDescription(),
            Properties: type.Properties?.Select(p => new ContractProperty(p.Name, p.Type.ToDescription(), p.IsRequired)).ToList(),
            AdditionalProperties: type.AdditionalProperties?.ToDescription());
    }

    private static TypeKind KindOf(string kind)
    {
        return kind switch
        {
            "string" => TypeKind.String,
            "integer" => TypeKind.Integer,
            "number" => TypeKind.Number,
            "boolean" => TypeKind.Boolean,
            "array" => TypeKind.Array,
            "object" => TypeKind.Object,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "type has no json kind")
        };
    }
}
