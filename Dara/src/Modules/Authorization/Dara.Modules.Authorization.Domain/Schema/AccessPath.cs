using System.Text.Json;
using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Schema;

// one way a caller holds a role on an entity, compiled from the schema (ADR-0035): from the entity, step by step along
// the relations (to their subjects, of any type of the graph), to a terminal that
// finds the caller; after every step an additional role of the caller on the reached entities that is one of the
// accepted roles of the step allows too (an additional role passes along the relations like a role of a relation)
public sealed record AccessPath(IReadOnlyList<PathStep> Steps, PathTerminal Terminal) : IValueObject
{
    public const int MaxSteps = 8;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false, Converters = { new JsonStringEnumConverter() } };

    // e.g. "Groups.Group#owner Identity.Client > self"
    [JsonIgnore]
    public string Text => string.Join(" > ", Steps.Select(s => s.Text).Append(Terminal.Text));

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static AccessPath FromJson(string json) =>
        JsonSerializer.Deserialize<AccessPath>(json, JsonOptions) ?? throw new InvalidOperationException("a stored access path is empty");

    public AccessPath Prepend(PathStep step) => this with { Steps = [step, .. Steps] };
}

public enum PathStepKind
{
    // the subjects of the tuples of a relation of the reached entities
    Relation,
    // the subjects of a relation of a type to itself, repeated up to MaxClosureHops times (a tree of folders)
    Closure
}

// FromType: the type of the reached entities before the step, ToType: after it (the subject type of the relation, the
// same type for a closure); AcceptedRoles: the roles on the entities reached by
// the step whose holder (by an additional role) is allowed
public sealed record PathStep(PathStepKind Kind, string FromType, string ToType, string? Relation, IReadOnlyList<string> AcceptedRoles)
{
    public const int MaxClosureHops = 32;

    [JsonIgnore]
    public string Text => Kind switch
    {
        PathStepKind.Relation => $"{FromType}#{Relation} {ToType}",
        _ => $"{FromType}#{Relation}*"
    };
}

public enum PathTerminalKind
{
    // the reached entities include the caller (a role the caller type holds on itself)
    Self,
    // a tuple of the relation of a reached entity names the caller (or every entity, "*") as its subject
    Grant
}

public sealed record PathTerminal(PathTerminalKind Kind, string? Relation)
{
    public static readonly PathTerminal Self = new(PathTerminalKind.Self, null);

    public static PathTerminal Grant(string relation) => new(PathTerminalKind.Grant, relation);

    [JsonIgnore]
    public string Text => Kind == PathTerminalKind.Self ? "self" : $"#{Relation}@caller";
}
