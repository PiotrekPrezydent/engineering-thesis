namespace Dara.Modules.Authorization.Domain.RelationGraphs;

// who has a permission on an object, as a tree the evaluator walks
public abstract record CompiledRule
{
    // the caller is the object itself, no tuple is needed
    public sealed record Self : CompiledRule;

    // who is in the relation with the object
    public sealed record DirectRelation(string Relation) : CompiledRule;

    // who has another permission on the same object
    public sealed record ComputedUserset(string Permission) : CompiledRule;

    // who has the permission on a parent, or is in the relation with it; TupleRelation points to the parent
    public sealed record TupleToUserset(string TupleRelation, string TargetName, bool IsPermission) : CompiledRule;

    public sealed record Union(IReadOnlyList<CompiledRule> Children) : CompiledRule;

    public sealed record Intersection(IReadOnlyList<CompiledRule> Children) : CompiledRule;

    public sealed record Exclusion(CompiledRule Base, CompiledRule Subtract) : CompiledRule;
}
