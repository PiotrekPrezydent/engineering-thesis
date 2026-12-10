using Dara.Modules.Authorization.Domain.RelationTuples.Events;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Modules.Authorization.Domain.RelationTuples;

// a fact of the graph: object#relation@subject, e.g. group:g1#member@member:c7; the five texts are the key, an id is
// a guid in its "D" form. A subject type is a resource (user) or everybody in a relation with one (group#member).
// What the schema says about the relation comes from the caller, the schema is not a part of the domain
public class RelationTuple : Entity, IAggregateRoot
{
    public string ObjectType { get; private set; }
    public string ObjectId { get; private set; }
    public string Relation { get; private set; }
    public string SubjectType { get; private set; }
    public string SubjectId { get; private set; }

    private RelationTuple() { }

    // from a fact of a module, which is the truth about its own entities
    public static RelationTuple Create(string objectType, string objectId, string relation, string subjectType, string subjectId)
    {
        return new RelationTuple
        {
            ObjectType = objectType,
            ObjectId = objectId,
            Relation = relation,
            SubjectType = subjectType,
            SubjectId = subjectId
        };
    }

    // by a caller through the api
    public static RelationTuple Grant(string objectType, string objectId, string relation, string subjectType, string subjectId,
        bool isDeclared, bool isGrantable, bool managesAccess)
    {
        var tuple = Create(objectType, objectId, relation, subjectType, subjectId);
        tuple.CheckRule(new RelationMustBeDeclaredRule(isDeclared, objectType, relation, subjectType));
        tuple.CheckGranter(isGrantable, managesAccess);
        tuple.AddDomainEvent(new RelationGrantedDomainEvent(objectType, objectId, relation, subjectType, subjectId));
        return tuple;
    }

    // by a caller through the api, on the same terms as a grant; the repository removes the tuple afterwards
    public void Revoke(bool isGrantable, bool managesAccess)
    {
        CheckGranter(isGrantable, managesAccess);
        AddDomainEvent(new RelationRevokedDomainEvent(ObjectType, ObjectId, Relation, SubjectType, SubjectId));
    }

    private void CheckGranter(bool isGrantable, bool managesAccess)
    {
        CheckRule(new RelationMustBeGrantableRule(isGrantable, ObjectType, Relation));
        CheckRule(new GranterMustManageAccessRule(managesAccess));
    }
}
