namespace Dara.Server.Modules.Plugins.Integration;

// transport only, flat; the kind says which fields matter: string, integer, number, boolean, array, object
public record TypeDto(
    string Kind,
    bool IsNullable,
    string? Format = null,
    string? Pattern = null,
    int? MinLength = null,
    int? MaxLength = null,
    decimal? Minimum = null,
    decimal? Maximum = null,
    IReadOnlyList<string>? Enum = null,
    int? MinItems = null,
    int? MaxItems = null,
    TypeDto? Items = null,
    IReadOnlyList<PropertyDto>? Properties = null,
    TypeDto? AdditionalProperties = null);
