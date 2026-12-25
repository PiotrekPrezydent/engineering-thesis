using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples.Events;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Modules.Authorization.Domain.RelationTuples;

// an edge between two objects: object#relation@subject, e.g. group:g1#member@member:c7; the ids are guids in their "D"
// form. With SubjectRelation the subject is everybody in that relation with it: group:g1#member
public class RelationTuple : Entity, IAggregateRoot
{
    public RelationTupleId Id { get; private set; }
    public string ObjectType { get; private set; }
    public string ObjectId { get; private set; }
    public string Relation { get; private set; }
    public string SubjectType { get; private set; }
    public string SubjectId { get; private set; }
    public string? SubjectRelation { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private RelationTuple() { }
#pragma warning restore CS8618

    public static RelationTuple Create(RelationGraph graph, string objectType, Guid objectId, string relation, SubjectReference subject)
    {
        var tuple = new RelationTuple
        {
            Id = new RelationTupleId(Guid.NewGuid()),
            ObjectType = objectType,
            ObjectId = objectId.ToString(),
            Relation = relation,
            SubjectType = subject.Type,
            SubjectId = subject.Id.ToString(),
            SubjectRelation = subject.Relation
        };
        tuple.CheckRule(new RelationMustBeDeclaredRule(graph, objectType, relation, subject));
        return tuple;
    }

    // by a caller through the api
    public static RelationTuple Grant(RelationGraph graph, string objectType, Guid objectId, string relation, SubjectReference subject, bool managesAccess)
    {
        var tuple = Create(graph, objectType, objectId, relation, subject);
        tuple.CheckGranter(graph, managesAccess);
        tuple.AddDomainEvent(new RelationGrantedDomainEvent(
            tuple.ObjectType, tuple.ObjectId, tuple.Relation, tuple.SubjectType, tuple.SubjectId, tuple.SubjectRelation));
        return tuple;
    }

    // by a caller through the api, on the same terms as a grant; the repository removes the tuple afterwards
    public void Revoke(RelationGraph graph, bool managesAccess)
    {
        CheckGranter(graph, managesAccess);
        AddDomainEvent(new RelationRevokedDomainEvent(ObjectType, ObjectId, Relation, SubjectType, SubjectId, SubjectRelation));
    }

    private void CheckGranter(RelationGraph graph, bool managesAccess)
    {
        CheckRule(new RelationMustBeGrantableRule(graph, ObjectType, Relation));
        CheckRule(new GranterMustManageAccessRule(managesAccess));
    }
}
