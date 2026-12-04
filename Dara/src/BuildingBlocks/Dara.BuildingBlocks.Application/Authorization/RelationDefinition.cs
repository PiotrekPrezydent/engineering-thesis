using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.BuildingBlocks.Application.Authorization;

// a relation of an entity of the module (the object) to an entity of any type of the one graph of the server (the
// subject), e.g. groups.group#member@identity.client: "the subject is a member of the object" (ADR-0035); a type of
// another module is named by its code (SubjectTypeCode, e.g. "identity.user"), so no module references another one;
// the module publishes its tuples when the state changes, the schema says what it gives:
// Grants: roles on the object the subject itself holds; only when the subject type is the caller type (the subject is
// a caller), checked when the schema is compiled;
// Passes: (code of a role on the subject, role on the object) pairs: whoever holds the first on the subject holds the
// second on the object (the owner of a collection owns its plugins); a relation whose subject type is its object type
// (a tree, groups in groups) may pass a role only to itself, the check follows it up to a depth limit;
// IsManageable: its tuples are also established and removed through the api of Authorization by a caller that manages
// access to the object and every role the relation gives there (Admin, Authorized, Viewer of a resource); the module
// publishes the facts of its state either way
public sealed record RelationDefinition(string Name, EntityTypeDefinition ObjectType, string SubjectTypeCode)
{
    // a subject of a type of the same module
    public RelationDefinition(string name, EntityTypeDefinition objectType, EntityTypeDefinition subjectType)
        : this(name, objectType, subjectType.Code)
    {
    }

    public IReadOnlyCollection<RoleDefinition> Grants { get; init; } = [];

    public IReadOnlyCollection<RolePass> Passes { get; init; } = [];

    public bool IsManageable { get; init; }

    public RelationEstablishedIntegrationEvent Established(Guid objectId, Guid subjectId, DateTime occurredOn)
    {
        return Established(EntityIds.Of(objectId), EntityIds.Of(subjectId), occurredOn);
    }

    // subjectId may be EntityIds.All: every entity of the subject type
    public RelationEstablishedIntegrationEvent Established(string objectId, string subjectId, DateTime occurredOn)
    {
        return new RelationEstablishedIntegrationEvent(Guid.NewGuid(), occurredOn, ObjectType.Code, objectId, Name, SubjectTypeCode, subjectId);
    }

    public RelationRemovedIntegrationEvent Removed(Guid objectId, Guid subjectId, DateTime occurredOn)
    {
        return Removed(EntityIds.Of(objectId), EntityIds.Of(subjectId), occurredOn);
    }

    public RelationRemovedIntegrationEvent Removed(string objectId, string subjectId, DateTime occurredOn)
    {
        return new RelationRemovedIntegrationEvent(Guid.NewGuid(), occurredOn, ObjectType.Code, objectId, Name, SubjectTypeCode, subjectId);
    }
}

// whoever holds the role OnSubjectCode on the subject of a tuple holds OnObject on its object; the code of a role of
// another module is text (e.g. "identity.user#main_panel"), checked when the schema is compiled
public sealed record RolePass(string OnSubjectCode, RoleDefinition OnObject)
{
    // a role of a subject type of the same module
    public RolePass(RoleDefinition onSubject, RoleDefinition onObject)
        : this(onSubject.Code, onObject)
    {
    }
}
