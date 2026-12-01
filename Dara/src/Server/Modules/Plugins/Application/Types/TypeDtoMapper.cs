using Dara.Server.Modules.Plugins.Domain.Types;
using Dara.Server.Modules.Plugins.Integration;

namespace Dara.Server.Modules.Plugins.Application.Types;

// the domain type to the flat transport type of the published language
public static class TypeDtoMapper
{
    public static TypeDto ToDto(TypeDescription type)
    {
        return type switch
        {
            StringType s => new TypeDto("string", s.IsNullable, s.Format, s.Pattern, s.MinLength, s.MaxLength, Enum: s.Enum),
            IntegerType i => new TypeDto("integer", i.IsNullable, Minimum: i.Minimum, Maximum: i.Maximum),
            NumberType n => new TypeDto("number", n.IsNullable, Minimum: n.Minimum, Maximum: n.Maximum),
            BooleanType b => new TypeDto("boolean", b.IsNullable),
            ArrayType a => new TypeDto("array", a.IsNullable, MinItems: a.MinItems, MaxItems: a.MaxItems, Items: ToDto(a.Items)),
            ObjectType o => new TypeDto("object", o.IsNullable,
                Properties: o.Properties.Select(p => new PropertyDto(p.Name, ToDto(p.Type), p.IsRequired)).ToList(),
                AdditionalProperties: o.AdditionalProperties is null ? null : ToDto(o.AdditionalProperties)),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "type has no transport kind")
        };
    }
}
