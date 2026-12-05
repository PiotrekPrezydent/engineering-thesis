using Dara.BuildingBlocks.Domain;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Modules.Authorization.Domain.RelationTuples;

// a fact of the graph: object#relation@subject, e.g. groups.group:g1#member@identity.client:c7; the five values are the
// key, ids are text (a guid in its "D" form); kept from RelationEstablished, RelationRemoved and EntityRemoved of the
// modules and, for a relation marked Grantable, from a grant or a revoke of a caller with manage_access on the object
public class RelationTuple : Entity, IAggregateRoot
{
    public string ObjectType { get; private set; }
    public string ObjectId { get; private set; }
    public string Relation { get; private set; }
    public string SubjectType { get; private set; }
    public string SubjectId { get; private set; }

    private RelationTuple() { }

    // only a relation the schema declares, with its subject type
    public static RelationTuple Establish(AccessSchema schema, string objectType, string objectId, string relation, string subjectType,
        string subjectId)
    {
        var tuple = new RelationTuple
        {
            ObjectType = objectType,
            ObjectId = objectId,
            Relation = relation,
            SubjectType = subjectType,
            SubjectId = subjectId
        };
        tuple.CheckRule(new RelationMustBeDeclaredRule(schema.FindRelation(objectType, relation), objectType, relation, subjectType));
        return tuple;
    }

    // by a caller through the api: a grantable relation, a granter with manage_access on the object (or the
    // administrator of the server), not twice
    public static RelationTuple Grant(AccessSchema schema, string objectType, string objectId, string relation, string subjectType,
        string subjectId, GranterAccess granter, bool isEstablished)
    {
        var tuple = Establish(schema, objectType, objectId, relation, subjectType, subjectId);
        tuple.CheckGranter(schema, granter);
        tuple.CheckRule(new RelationCannotBeEstablishedTwiceRule(isEstablished));
        return tuple;
    }

    // by a caller through the api, on the same terms as a grant; the repository removes it afterwards
    public void Revoke(AccessSchema schema, GranterAccess granter)
    {
        CheckGranter(schema, granter);
    }

    private void CheckGranter(AccessSchema schema, GranterAccess granter)
    {
        CheckRule(new RelationMustBeGrantableRule(schema.FindRelation(ObjectType, Relation), ObjectType, Relation));
        CheckRule(new GranterMustManageAccessRule(granter));
    }
}

// what the caller that grants or revokes a relation holds, as the evaluator found it: the permission manage_access of
// the object, or authorization.server:administer on the server
public sealed record GranterAccess(bool HasManageAccess, bool IsServerAdmin) : IValueObject
{
    public bool ManagesAccess => IsServerAdmin || HasManageAccess;
}
