using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples.Events;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;

namespace Dara.Modules.Authorization.Domain.RelationTuples;

// an edge between two objects: object#relation@subject, e.g. group:g1#member@member:c7; the ids are guids in their "D"
// form. With SubjectRelation the subject is everybody in that relation with it: group:g1#member. A tuple taken away
// stays inactive, so an older change that comes late is recognized
public class RelationTuple : Entity, IAggregateRoot
{
    public RelationTupleId Id { get; private set; }
    public string ObjectType { get; private set; }
    public string ObjectId { get; private set; }
    public string Relation { get; private set; }
    public string SubjectType { get; private set; }
    public string SubjectId { get; private set; }
    public string? SubjectRelation { get; private set; }

    private ObjectReference Object => new(ObjectType, Guid.Parse(ObjectId));
    private SubjectReference Subject => new(SubjectType, Guid.Parse(SubjectId), SubjectRelation);

    // only an active tuple gives a permission
    public bool IsActive { get; private set; }

    // of the last change made by the module that owns the object, 0 when there was none
    public long SourceSequence { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private RelationTuple() { }
#pragma warning restore CS8618

    // inactive until it is added or granted
    public static RelationTuple Create(RelationGraph graph, ObjectReference obj, string relation, SubjectReference subject)
    {
        CheckRule(new RelationMustBeDeclaredRule(graph, obj.Type, relation, subject));

        return new RelationTuple
        {
            Id = new RelationTupleId(Guid.NewGuid()),
            ObjectType = obj.Type,
            ObjectId = obj.Id.ToString(),
            Relation = relation,
            SubjectType = subject.Type,
            SubjectId = subject.Id.ToString(),
            SubjectRelation = subject.Relation
        };
    }

    // by the module that owns the object
    public void Add(long sourceSequence)
    {
        Change(isActive: true, sourceSequence);
    }

    // by the module that owns the object
    public void Remove(long sourceSequence)
    {
        Change(isActive: false, sourceSequence);
    }

    // by a caller through the api
    public void Grant(RelationGraph graph, bool managesAccess)
    {
        CheckGranter(graph, managesAccess);
        if (IsActive)
            return;

        IsActive = true;
        AddDomainEvent(new RelationGrantedDomainEvent(Object, Relation, Subject));
    }

    // by a caller through the api, on the same terms as a grant
    public void Revoke(RelationGraph graph, bool managesAccess)
    {
        CheckGranter(graph, managesAccess);
        CheckRule(new RelationMustBeEstablishedRule(this));

        IsActive = false;
        AddDomainEvent(new RelationRevokedDomainEvent(Object, Relation, Subject));
    }

    // one domain event may change a tuple more than once, so an equal sequence is not older
    private void Change(bool isActive, long sourceSequence)
    {
        if (sourceSequence < SourceSequence)
            return;

        IsActive = isActive;
        SourceSequence = sourceSequence;
    }

    private void CheckGranter(RelationGraph graph, bool managesAccess)
    {
        CheckRule(new RelationMustBeGrantableRule(graph, ObjectType, Relation));
        CheckRule(new GranterMustManageAccessRule(managesAccess));
    }
}
