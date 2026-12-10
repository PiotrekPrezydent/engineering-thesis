namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

public sealed record RelationSchema(
    Relation Relation,
    IReadOnlyList<Resource> AllowedSubjects,
    IReadOnlyList<SubjectSet> AllowedSubjectSets)
{
    public sealed class Builder(Relation relation)
    {
        readonly List<Resource> _subjects = [];
        readonly List<SubjectSet> _subjectSets = [];

        public Builder AllowsSubject(Resource subject)
        {
            _subjects.Add(subject);
            return this;
        }

        public Builder AllowsSubjectSet(Resource subject, Relation subjectRelation)
        {
            _subjectSets.Add(new SubjectSet(subject, subjectRelation));
            return this;
        }

        public RelationSchema Build() => new(relation, [.. _subjects], [.. _subjectSets]);
    }
}
