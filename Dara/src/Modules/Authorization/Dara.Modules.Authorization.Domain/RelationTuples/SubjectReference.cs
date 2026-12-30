namespace Dara.Modules.Authorization.Domain.RelationTuples;

// one object, or with a relation everybody in it: group:{id}#member
public sealed record SubjectReference(string Type, Guid Id, string? Relation = null) : IValueObject
{
    // for a subject set (group:{id}#member) the object of the set
    public ObjectReference ToObject() => new(Type, Id);

    public override string ToString() => Relation is null ? $"{Type}:{Id}" : $"{Type}:{Id}#{Relation}";
}
