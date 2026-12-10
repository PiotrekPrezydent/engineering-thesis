namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// who may be in a relation: a resource, a set like group#member or a few of them joined with |
public sealed record RelationSubjects(IReadOnlyList<Resource> Resources, IReadOnlyList<SubjectSet> Sets)
{
    public static implicit operator RelationSubjects(Resource resource) => new([resource], []);
    public static implicit operator RelationSubjects(SubjectSet set) => new([], [set]);

    public static RelationSubjects operator |(RelationSubjects left, RelationSubjects right) =>
        new([.. left.Resources, .. right.Resources], [.. left.Sets, .. right.Sets]);
}

// lets the first subject be a plain name
public static class RelationSubjectsOperators
{
    extension(Resource)
    {
        public static RelationSubjects operator |(Resource left, RelationSubjects right) => (RelationSubjects)left | right;
    }

    extension(SubjectSet)
    {
        public static RelationSubjects operator |(SubjectSet left, RelationSubjects right) => (RelationSubjects)left | right;
    }
}
