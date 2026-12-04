using Dara.BuildingBlocks.Domain;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Domain.RoleAssignments.Rules;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.Domain.RelationTuples;

// a fact of the graph (ADR-0035): object#relation@subject, e.g. Groups.Group:g1#member@Identity.Client:c7; the five
// values are the key, ids are text (a guid in its "D" form), the subject "*" is every entity of the subject type;
// kept from RelationEstablished, RelationRemoved and EntityRemoved of the modules and, for a relation managed through
// the api (Admin, Authorized, Viewer of a resource), from a grant or a revoke of a caller that manages it
public class RelationTuple : Entity, IAggregateRoot
{
    public string ObjectType { get; private set; }
    public string ObjectId { get; private set; }
    public string Relation { get; private set; }
    public string SubjectType { get; private set; }
    public string SubjectId { get; private set; }

    private RelationTuple() { }

    // only a relation the schema declares, with its types; "*" only as the subject of a relation that grants roles
    // (public access: every caller holds them), never as an object
    public static RelationTuple Establish(CompiledSchema schema, string objectType, string objectId, string relation, string subjectType,
        string subjectId)
    {
        var declared = schema.FindRelation(objectType, relation);
        var tuple = new RelationTuple
        {
            ObjectType = objectType,
            ObjectId = objectId,
            Relation = relation,
            SubjectType = subjectType,
            SubjectId = subjectId
        };
        tuple.CheckRule(new RelationMustBeDeclaredRule(declared, objectType, relation, subjectType));
        tuple.CheckRule(new OnlyAGrantingRelationIsPublicRule(declared!, objectId, subjectId));
        return tuple;
    }

    // by a caller through the api: a managed relation, one subject, a granter that manages access to the object and
    // every role the relation gives there (or the administrator of the server), not twice
    public static RelationTuple Grant(CompiledSchema schema, string objectType, string objectId, string relation, string subjectType,
        string subjectId, GranterAccess granter, bool isEstablished)
    {
        var tuple = Establish(schema, objectType, objectId, relation, subjectType, subjectId);
        tuple.CheckManagement(schema.FindRelation(objectType, relation), granter);
        tuple.CheckRule(new RelationCannotBeEstablishedTwiceRule(isEstablished));
        return tuple;
    }

    // by a caller through the api, on the same terms as a grant; the repository removes it afterwards
    public void Revoke(CompiledSchema schema, GranterAccess granter)
    {
        CheckManagement(schema.FindRelation(ObjectType, Relation), granter);
    }

    private void CheckManagement(SchemaRelation? declared, GranterAccess granter)
    {
        CheckRule(new RelationMustBeManageableRule(declared, ObjectType, Relation));
        CheckRule(new ManagedRelationNamesOneSubjectRule(SubjectId));
        CheckRule(new GranterMustManageAccessRule(granter));
        CheckRule(new GranterMustManageTheRoleRule(granter, string.Join(", ", declared!.ObjectRoleCodes)));
    }
}
