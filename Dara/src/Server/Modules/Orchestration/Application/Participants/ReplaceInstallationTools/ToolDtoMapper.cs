using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Domain.Types;
using Dara.Server.Modules.Plugins.Integration;

namespace Dara.Server.Modules.Orchestration.Application.Participants.ReplaceInstallationTools;

// the flat published language of plugins to the own type model of orchestration; the kind picks the subtype
internal static class ToolDtoMapper
{
    public static ParticipantTool ToTool(ToolDto tool, InstallationId installationId)
    {
        return ParticipantTool.Create(
            new ToolId(tool.FunctionId),
            installationId,
            tool.Name,
            tool.Description,
            tool.Parameters.Select(ToParameter).ToList(),
            tool.Returns is null ? null : ToType(tool.Returns));
    }

    public static ToolParameter ToParameter(ToolParameterDto parameter)
    {
        return new ToolParameter(parameter.Name, parameter.Description, ToType(parameter.Type), parameter.IsRequired, parameter.DefaultJson);
    }

    public static TypeDescription ToType(TypeDto type)
    {
        TypeDescription description = type.Kind.ToLowerInvariant() switch
        {
            "string" => new StringType
            {
                Format = type.Format,
                Pattern = type.Pattern,
                MinLength = type.MinLength,
                MaxLength = type.MaxLength,
                Enum = type.Enum?.ToList()
            },
            "integer" => new IntegerType { Minimum = (long?)type.Minimum, Maximum = (long?)type.Maximum },
            "number" => new NumberType { Minimum = type.Minimum, Maximum = type.Maximum },
            "boolean" => new BooleanType(),
            "array" => new ArrayType(ToType(type.Items ?? throw Missing(type, nameof(type.Items))))
            {
                MinItems = type.MinItems,
                MaxItems = type.MaxItems
            },
            "object" => new ObjectType((type.Properties ?? []).Select(p => new PropertyDescription(p.Name, ToType(p.Type), p.IsRequired)).ToList())
            {
                AdditionalProperties = type.AdditionalProperties is null ? null : ToType(type.AdditionalProperties)
            },
            _ => throw new ArgumentOutOfRangeException(nameof(type), type.Kind, "unknown kind of type")
        };

        return description with { IsNullable = type.IsNullable };
    }

    private static ArgumentException Missing(TypeDto type, string field)
    {
        return new ArgumentException($"a type of kind {type.Kind} needs {field}", nameof(type));
    }
}
