namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// who may be in a relation: objects of a type (user) or everybody in a relation with one (group#member)
public readonly record struct SubjectTypeRef(ResourceType Type, RelationName? UsersetRelation = null)
{
    public bool IsUserset => UsersetRelation.HasValue;

    public static SubjectTypeRef Userset(ResourceType type, RelationName relation) => new(type, relation);

    public static implicit operator SubjectTypeRef(ResourceType type) => new(type);

    public override string ToString() => IsUserset ? $"{Type}#{UsersetRelation}" : Type.Value;
}
