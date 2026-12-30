using Dara.BuildingBlocks.Application.Exceptions;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;
using Dara.Modules.Plugins.Integration.Tools;
using Dara.Modules.Plugins.Integration.Types;

namespace Dara.Modules.Groups.Application.Members.InternalCommands.ReplaceMemberTools;

// the flat published language of plugins to the own type model of groups; the kind picks the subtype; a type this
// server does not know stays unknown on every attempt, so it is a permanent failure
internal static class ToolDtoMapper
{
    public static MemberTool ToTool(ToolDto tool)
    {
        return new MemberTool(
            tool.MethodKey,
            tool.Description,
            tool.Parameters.Select(ToParameter).ToList(),
            tool.Returns is null ? null : ToType(tool.Returns));
    }

    public static ToolParameter ToParameter(ToolParameterDto parameter)
    {
        return new ToolParameter(parameter.Name, parameter.Description, ToType(parameter.Type), parameter.IsRequired, parameter.DefaultJson);
    }

    public static TypeDescriptor ToType(TypeDto type)
    {
        // the kind comes from stored json, so it may be missing
        TypeDescriptor descriptor = type.Kind?.ToLowerInvariant() switch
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
            null => throw new PermanentFailureException($"a type of a tool needs {nameof(type.Kind)}"),
            _ => throw new PermanentFailureException($"unknown kind of type {type.Kind}")
        };

        return descriptor with { IsNullable = type.IsNullable };
    }

    private static PermanentFailureException Missing(TypeDto type, string field)
    {
        return new PermanentFailureException($"a type of kind {type.Kind} needs {field}");
    }
}
