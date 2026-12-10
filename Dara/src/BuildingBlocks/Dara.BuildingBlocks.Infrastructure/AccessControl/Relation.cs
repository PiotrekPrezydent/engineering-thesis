namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// a name only; the schema says on which resource it is and who may be in it
public sealed record Relation(string Name);

// everybody in the relation with an object of the resource, e.g. group#member
public sealed record SubjectSet(Resource Resource, Relation Relation);
