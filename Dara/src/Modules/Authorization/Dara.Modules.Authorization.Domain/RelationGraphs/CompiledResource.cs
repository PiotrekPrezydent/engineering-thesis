using System.Collections.Frozen;

namespace Dara.Modules.Authorization.Domain.RelationGraphs;

// Relations: the subjects each relation allows, a type (user) or everybody in a relation with one (group#member)
public sealed record CompiledResource(
    string Type,
    FrozenDictionary<string, FrozenSet<string>> Relations,
    FrozenDictionary<string, CompiledRule> Permissions);
