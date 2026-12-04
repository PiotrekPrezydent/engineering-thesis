using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Domain.Events;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// one relation of a resource: what holding it gives (Grants, Includes, Manages, HeldBySelf), whose tuples it has
// (From) and how a subject comes to hold it (Direct: the subject itself, a caller; Through: whoever holds a relation
// on the subject), whether the api of Authorization establishes its tuples (Manageable) and which domain events of
// the module establish, remove or change them (EstablishedOn, RemovedOn, ChangedOn: ADR-0035, point 20)
public sealed class RelationPolicyBuilder<TResource, TRelation, TPermission>
    where TResource : IAccessResource
    where TRelation : class, IResourceRelation<TResource>
    where TPermission : class, IResourcePermission<TResource>
{
    private readonly List<string> _permissions = [];
    private readonly List<string> _includes = [];
    private readonly List<string> _manages = [];
    private readonly List<(string SubjectRelation, string? ObjectRelation)> _passes = [];
    private readonly List<Func<RelationDefinition, RelationEventMarker>> _markers = [];

    internal RelationPolicyBuilder(string name)
    {
        Name = name;
    }

    internal string Name { get; }

    internal string? SubjectType { get; private set; }

    internal bool IsDirect { get; private set; }

    internal bool IsManageable { get; private set; }

    internal bool IsHeldBySelf { get; private set; }

    internal IReadOnlyList<string> PermissionCodes => _permissions;

    internal IReadOnlyList<string> IncludedRelations => _includes;

    internal IReadOnlyList<string> ManagedRelations => _manages;

    internal IReadOnlyList<(string SubjectRelation, string? ObjectRelation)> Passes => _passes;

    // a role for the engine: it gives something itself, has no tuples, or its tuples give it to their subject
    internal bool IsRole => _permissions.Count > 0 || _includes.Count > 0 || _manages.Count > 0 || IsHeldBySelf || SubjectType is null
                            || IsDirect || _passes.Any(p => p.ObjectRelation is null || p.ObjectRelation == Name);

    internal bool HasSubjectOnlySettings => IsDirect || IsManageable || _passes.Count > 0 || _markers.Count > 0;

    internal IEnumerable<string> ReferencedRelations() =>
        _includes.Concat(_manages).Concat(_passes.Where(p => p.ObjectRelation is not null).Select(p => p.ObjectRelation!));

    // the permissions on the object a holder of the relation has
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Grants(params TPermission[] permissions)
    {
        _permissions.AddRange(permissions.Select(p => p.Value).Where(p => !_permissions.Contains(p)));
        return this;
    }

    // relations a holder of this one holds too (the owner is an admin, the admin authorized)
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Includes(params TRelation[] relations)
    {
        _includes.AddRange(relations.Select(r => r.Value).Where(r => !_includes.Contains(r)));
        return this;
    }

    // relations a holder grants and revokes on the same object, as tuples through the api (when Manageable) or as
    // additional roles; needs the permission that manages access, its own or of an included relation
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Manages(params TRelation[] relations)
    {
        _manages.AddRange(relations.Select(r => r.Value).Where(r => !_manages.Contains(r)));
        return this;
    }

    // every entity of the caller type holds it on itself (a client acts as itself)
    public RelationPolicyBuilder<TResource, TRelation, TPermission> HeldBySelf()
    {
        IsHeldBySelf = true;
        return this;
    }

    // the subject type of its tuples: a resource of the module or the type code of another module
    public RelationPolicyBuilder<TResource, TRelation, TPermission> From<TSubject>() where TSubject : IAccessResource
    {
        return From(TSubject.ResourceType);
    }

    public RelationPolicyBuilder<TResource, TRelation, TPermission> From(string subjectType)
    {
        if (SubjectType is not null && SubjectType != subjectType)
            throw new InvalidOperationException($"relation {TResource.ResourceType}#{Name} has subject {SubjectType}, not {subjectType}");

        SubjectType = subjectType;
        return this;
    }

    // the subject of a tuple holds the relation itself; only a caller may be such a subject
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Direct()
    {
        IsDirect = true;
        return this;
    }

    // whoever holds subjectRelation on the subject of a tuple holds onObject (by default this relation) on its object
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Through(string subjectRelation, TRelation? onObject = default)
    {
        _passes.Add((subjectRelation, onObject?.Value));
        return this;
    }

    public RelationPolicyBuilder<TResource, TRelation, TPermission> Through<TSubject>(IResourceRelation<TSubject> subjectRelation, TRelation? onObject = default)
        where TSubject : IAccessResource
    {
        From<TSubject>();
        return Through(subjectRelation.Value, onObject);
    }

    // its tuples are established and removed through the api of Authorization too (admin, authorized, viewer)
    public RelationPolicyBuilder<TResource, TRelation, TPermission> Manageable()
    {
        IsManageable = true;
        return this;
    }

    // after the domain event the tuple (object, subject) exists; when: only some events of the type establish it
    public RelationPolicyBuilder<TResource, TRelation, TPermission> EstablishedOn<TEvent>(Func<TEvent, (Guid Object, Guid Subject)> tuple,
        Func<TEvent, bool>? when = null) where TEvent : IDomainEvent
    {
        _markers.Add(definition => new RelationEventMarker(typeof(TEvent), (e, bus) =>
        {
            var domainEvent = (TEvent)e;
            if (when is not null && !when(domainEvent))
                return Task.CompletedTask;

            var (objectId, subjectId) = tuple(domainEvent);
            return bus.PublishAsync(definition.Established(objectId, subjectId, e.OccuredOn));
        }));
        return this;
    }

    // after the domain event the tuple (object, subject) is gone
    public RelationPolicyBuilder<TResource, TRelation, TPermission> RemovedOn<TEvent>(Func<TEvent, (Guid Object, Guid Subject)> tuple,
        Func<TEvent, bool>? when = null) where TEvent : IDomainEvent
    {
        _markers.Add(definition => new RelationEventMarker(typeof(TEvent), (e, bus) =>
        {
            var domainEvent = (TEvent)e;
            if (when is not null && !when(domainEvent))
                return Task.CompletedTask;

            var (objectId, subjectId) = tuple(domainEvent);
            return bus.PublishAsync(definition.Removed(objectId, subjectId, e.OccuredOn));
        }));
        return this;
    }

    // after the domain event every tuple of the list exists (the steps of a new plan, the tools of an installation)
    public RelationPolicyBuilder<TResource, TRelation, TPermission> EstablishedOnEach<TEvent>(Func<TEvent, IEnumerable<(Guid Object, Guid Subject)>> tuples)
        where TEvent : IDomainEvent
    {
        _markers.Add(definition => new RelationEventMarker(typeof(TEvent), async (e, bus) =>
        {
            foreach (var (objectId, subjectId) in tuples((TEvent)e))
                await bus.PublishAsync(definition.Established(objectId, subjectId, e.OccuredOn));
        }));
        return this;
    }

    // after the domain event no tuple of the list exists
    public RelationPolicyBuilder<TResource, TRelation, TPermission> RemovedOnEach<TEvent>(Func<TEvent, IEnumerable<(Guid Object, Guid Subject)>> tuples)
        where TEvent : IDomainEvent
    {
        _markers.Add(definition => new RelationEventMarker(typeof(TEvent), async (e, bus) =>
        {
            foreach (var (objectId, subjectId) in tuples((TEvent)e))
                await bus.PublishAsync(definition.Removed(objectId, subjectId, e.OccuredOn));
        }));
        return this;
    }

    // after the domain event the object has another subject: the old tuple is removed and the new one established
    // (either may be missing: a first owner, an owner taken away)
    public RelationPolicyBuilder<TResource, TRelation, TPermission> ChangedOn<TEvent>(Func<TEvent, (Guid Object, Guid? OldSubject, Guid? NewSubject)> change)
        where TEvent : IDomainEvent
    {
        _markers.Add(definition => new RelationEventMarker(typeof(TEvent), async (e, bus) =>
        {
            var (objectId, oldSubject, newSubject) = change((TEvent)e);
            if (oldSubject == newSubject)
                return;

            if (oldSubject is { } old)
                await bus.PublishAsync(definition.Removed(objectId, old, e.OccuredOn));
            if (newSubject is { } subject)
                await bus.PublishAsync(definition.Established(objectId, subject, e.OccuredOn));
        }));
        return this;
    }

    internal IEnumerable<RelationEventMarker> Markers(RelationDefinition definition) => _markers.Select(m => m(definition));
}
