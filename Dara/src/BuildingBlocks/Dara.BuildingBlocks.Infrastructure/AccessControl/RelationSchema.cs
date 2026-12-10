namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

public sealed record RelationSchema(
    Relation Relation,
    IReadOnlyList<Resource> AllowedSubjects,
    IReadOnlyList<SubjectSet> AllowedSubjectSets);
