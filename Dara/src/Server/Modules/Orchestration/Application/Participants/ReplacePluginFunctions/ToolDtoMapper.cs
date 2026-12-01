using Dara.Server.Modules.Plugins.Integration;
using Dara.Shared.Contracts.Functions;

namespace Dara.Server.Modules.Orchestration.Application.Participants.ReplacePluginFunctions;

// the published language of plugins to the function contract of orchestration
public static class ToolDtoMapper
{
    public static PluginFunctionSnapshot ToSnapshot(ToolDto tool)
    {
        return new PluginFunctionSnapshot(tool.FunctionId, ToDescription(tool));
    }

    public static FunctionDescription ToDescription(ToolDto tool)
    {
        var parameters = tool.Parameters
            .Select(p => new Shared.Contracts.Functions.PropertyDescription(
                p.Name,
                ToType(p.Type) with { Description = p.Description, Default = p.DefaultJson },
                p.IsRequired))
            .ToList();

        return new FunctionDescription(tool.Name, tool.Description, parameters, tool.Returns is null ? null : ToType(tool.Returns));
    }

    public static Shared.Contracts.Functions.TypeDescription ToType(TypeDto type)
    {
        return new Shared.Contracts.Functions.TypeDescription(
            Enum.Parse<TypeKind>(type.Kind, ignoreCase: true),
            type.IsNullable,
            Format: type.Format,
            Pattern: type.Pattern,
            MinLength: type.MinLength,
            MaxLength: type.MaxLength,
            Minimum: type.Minimum,
            Maximum: type.Maximum,
            MinItems: type.MinItems,
            MaxItems: type.MaxItems,
            Enum: type.Enum,
            Items: type.Items is null ? null : ToType(type.Items),
            Properties: type.Properties?
                .Select(p => new Shared.Contracts.Functions.PropertyDescription(p.Name, ToType(p.Type), p.IsRequired))
                .ToList(),
            AdditionalProperties: type.AdditionalProperties is null ? null : ToType(type.AdditionalProperties));
    }
}
