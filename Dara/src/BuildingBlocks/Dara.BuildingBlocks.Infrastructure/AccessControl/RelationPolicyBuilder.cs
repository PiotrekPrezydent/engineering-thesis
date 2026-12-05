using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// one relation of a resource: the type of its subjects (Of), what it gives on the object (Grants: to a caller its
// tuple names; Passes(p).As(...): to whoever holds p on its subject), whether a caller with manage_access on the
// object grants and revokes it through the api (Grantable) and which domain events of the module establish, remove or
// change its tuples (EstablishedOn, RemovedOn, ChangedOn)
public sealed class RelationPolicyBuilder<TResource, TRelation, TPermission>
    where TResource : IAccessResource
    where TRelation : class, IResourceRelation<TResource>
    where TPermission : class, IResourcePermission<TResource>
{
    private readonly List<string> _grants = [];
    private readonly List<(string OnSubject, List<string> OnObject)> _passes = [];
    private readonly List<Func<string, RelationEventMarker>> _markers = [];

    internal RelationPolicyBuilder(string name)
    {
        Name = name;
    }

    internal string Name { get; }

    internal string? SubjectType { get; private set; }

    internal bool IsGrantable { get; private set; }

    internal IReadOnlyList<string> GrantedPermissions => _grants;

    internal IReadOnlyList<(string OnSubject, List<string> OnObject)> PassedPermissions => _passes;

    // the subject type of its tuples: a resource of the module
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Of<TSubject>() where TSubject : IAccessResource
    {
        return Of(TSubject.ResourceType);
    }

    // or a type another module publishes in its Integration assembly (IdentityAccess.Client)
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Of(string subjectType)
    {
        if (SubjectType is not null && SubjectType != subjectType)
            throw new InvalidOperationException($"relation {TResource.ResourceType}#{Name} has subject {SubjectType}, not {subjectType}");

        SubjectType = subjectType;
        return this;
    }

    // the permissions on the object a caller holds when a tuple names it (or a client it acts as)
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Grants(params TPermission[] permissions)
    {
        _grants.AddRange(permissions.Select(p => p.Value).Where(p => !_grants.Contains(p)));
        return this;
    }

    // an arrow: whoever holds onSubject (a permission of the subject type) on a subject of the relation holds what As
    // names on the object, e.g. Relation(Group).Of(GroupsAccess.Group).Passes(GroupsAccess.GroupRead).As(Read)
    public PassBuilder Passes(IAccessPermission onSubject)
    {
        var onObject = new List<string>();
        _passes.Add((onSubject.Value, onObject));
        return new PassBuilder(this, onObject);
    }

    // its tuples are added and removed through the api of Authorization too, by a caller with manage_access on the object
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Grantable()
    {
        IsGrantable = true;
        return this;
    }

    // after the domain event the tuple (object, subject) exists; when: only some events of the type establish it
    public RelationPolicyBuilder<TResource, TRelation, TPermission> EstablishedOn<TEvent>(Func<TEvent, (Guid Object, Guid Subject)> tuple,
        Func<TEvent, bool>? when = null) where TEvent : IDomainEvent
    {
        return Mark<TEvent>((e, publisher) => when is null || when(e) ? publisher.EstablishAsync(tuple(e)) : Task.CompletedTask);
    }

    // after the domain event the tuple (object, subject) is gone
    public RelationPolicyBuilder<TResource, TRelation, TPermission> RemovedOn<TEvent>(Func<TEvent, (Guid Object, Guid Subject)> tuple,
        Func<TEvent, bool>? when = null) where TEvent : IDomainEvent
    {
        return Mark<TEvent>((e, publisher) => when is null || when(e) ? publisher.RemoveAsync(tuple(e)) : Task.CompletedTask);
    }

    // after the domain event every tuple of the list exists (the steps of a new plan, the tools of an installation)
    public RelationPolicyBuilder<TResource, TRelation, TPermission> EstablishedOnEach<TEvent>(Func<TEvent, IEnumerable<(Guid Object, Guid Subject)>> tuples)
        where TEvent : IDomainEvent
    {
        return Mark<TEvent>(async (e, publisher) =>
        {
            foreach (var tuple in tuples(e))
                await publisher.EstablishAsync(tuple);
        });
    }

    // after the domain event no tuple of the list exists
    public RelationPolicyBuilder<TResource, TRelation, TPermission> RemovedOnEach<TEvent>(Func<TEvent, IEnumerable<(Guid Object, Guid Subject)>> tuples)
        where TEvent : IDomainEvent
    {
        return Mark<TEvent>(async (e, publisher) =>
        {
            foreach (var tuple in tuples(e))
                await publisher.RemoveAsync(tuple);
        });
    }

    // after the domain event the object has another subject: the old tuple is removed and the new one established
    // (either may be missing: a first owner, an owner taken away)
    public RelationPolicyBuilder<TResource, TRelation, TPermission> ChangedOn<TEvent>(Func<TEvent, (Guid Object, Guid? OldSubject, Guid? NewSubject)> change)
        where TEvent : IDomainEvent
    {
        return Mark<TEvent>(async (e, publisher) =>
        {
            var (objectId, oldSubject, newSubject) = change(e);
            if (oldSubject == newSubject)
                return;

            if (oldSubject is { } old)
                await publisher.RemoveAsync((objectId, old));
            if (newSubject is { } subject)
                await publisher.EstablishAsync((objectId, subject));
        });
    }

    internal IEnumerable<RelationEventMarker> Markers(string objectType) => _markers.Select(m => m(objectType));

    private RelationPolicyBuilder<TResource, TRelation, TPermission> Mark<TEvent>(Func<TEvent, TuplePublisher, Task> publish) where TEvent : IDomainEvent
    {
        _markers.Add(objectType => new RelationEventMarker(typeof(TEvent),
            (e, bus) => publish((TEvent)e, new TuplePublisher(bus, objectType, Name, SubjectType!, e.OccuredOn))));
        return this;
    }

    public sealed class PassBuilder
    {
        private readonly RelationPolicyBuilder<TResource, TRelation, TPermission> _relation;
        private readonly List<string> _onObject;

        internal PassBuilder(RelationPolicyBuilder<TResource, TRelation, TPermission> relation, List<string> onObject)
        {
            _relation = relation;
            _onObject = onObject;
        }

        public RelationPolicyBuilder<TResource, TRelation, TPermission> As(params TPermission[] permissions)
        {
            _onObject.AddRange(permissions.Select(p => p.Value).Where(p => !_onObject.Contains(p)));
            return _relation;
        }
    }

    private sealed record TuplePublisher(IEventBus Bus, string ObjectType, string Relation, string SubjectType, DateTime OccurredOn)
    {
        public Task EstablishAsync((Guid Object, Guid Subject) tuple) =>
            Bus.PublishAsync(new RelationEstablishedIntegrationEvent(Guid.NewGuid(), OccurredOn, ObjectType, EntityIds.Of(tuple.Object), Relation,
                SubjectType, EntityIds.Of(tuple.Subject)));

        public Task RemoveAsync((Guid Object, Guid Subject) tuple) =>
            Bus.PublishAsync(new RelationRemovedIntegrationEvent(Guid.NewGuid(), OccurredOn, ObjectType, EntityIds.Of(tuple.Object), Relation,
                SubjectType, EntityIds.Of(tuple.Subject)));
    }
}
