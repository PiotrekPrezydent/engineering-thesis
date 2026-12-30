namespace Dara.Modules.Authorization.Domain.RelationTuples;

// an object of any module, by the type it has in the graph and its id: group:{id}
public sealed record ObjectReference(string Type, Guid Id) : IValueObject
{
    public override string ToString() => $"{Type}:{Id}";
}
