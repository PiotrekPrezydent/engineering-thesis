using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// the policy of one resource type: its relations, what each gives and the domain events that change them; a permission
// is the sum of what grants it, like "permission read = self + owner + member + group->groups.group:read" in SpiceDB:
// Self().Grants(...) for the caller type, Relation(r).Grants(...) for a tuple that names the caller,
// Relation(r).Passes(p).As(...) for an arrow to the permission p of the subject of r
public sealed class ResourcePolicyBuilder<TResource, TRelation, TPermission> : IResourcePolicy
    where TResource : IAccessResource
    where TRelation : class, IResourceRelation<TResource>
    where TPermission : class, IResourcePermission<TResource>
{
    private readonly List<RelationPolicyBuilder<TResource, TRelation, TPermission>> _relations = [];
    private readonly List<string> _selfGrants = [];
    private readonly List<(Type EventType, Func<IDomainEvent, IEnumerable<Guid>> Ids)> _removedOn = [];
    private string? _actAs;

    public string ResourceType => TResource.ResourceType;

    public RelationPolicyBuilder<TResource, TRelation, TPermission> Relation(TRelation relation)
    {
        var existing = _relations.FirstOrDefault(r => r.Name == relation.Value);
        if (existing is not null)
            return existing;

        var builder = new RelationPolicyBuilder<TResource, TRelation, TPermission>(relation.Value);
        _relations.Add(builder);
        return builder;
    }

    // the permissions the caller holds on itself (only on the caller type)
    public ResourcePolicyBuilder<TResource, TRelation, TPermission> SelfGrants(params TPermission[] permissions)
    {
        _selfGrants.AddRange(permissions.Select(p => p.Value).Where(p => !_selfGrants.Contains(p)));
        return this;
    }

    // the one resource whose entities call the server (identity.client); a tuple that names a client matches the caller
    // when it is that client or holds actAs on it
    public ResourcePolicyBuilder<TResource, TRelation, TPermission> IsCaller(TPermission actAs)
    {
        _actAs = actAs.Value;
        return this;
    }

    // the entity is gone for good after this domain event: its tuples disappear, as the object and as the subject
    public ResourcePolicyBuilder<TResource, TRelation, TPermission> RemovedOn<TEvent>(Func<TEvent, Guid> id) where TEvent : IDomainEvent
    {
        _removedOn.Add((typeof(TEvent), e => [id((TEvent)e)]));
        return this;
    }

    // every entity of the list is gone after this domain event (the tools an installation no longer has)
    public ResourcePolicyBuilder<TResource, TRelation, TPermission> RemovedOnEach<TEvent>(Func<TEvent, IEnumerable<Guid>> ids) where TEvent : IDomainEvent
    {
        _removedOn.Add((typeof(TEvent), e => ids((TEvent)e)));
        return this;
    }

    ResourcePolicyParts IResourcePolicy.Build()
    {
        var errors = new List<string>();
        var terms = new Dictionary<string, List<PermissionTerm>>(StringComparer.Ordinal);

        void Add(string permission, PermissionTerm term)
        {
            if (!terms.TryGetValue(permission, out var list))
                terms[permission] = list = [];
            if (!list.Contains(term))
                list.Add(term);
        }

        foreach (var permission in _selfGrants)
            Add(permission, PermissionTerm.Self);

        if (_selfGrants.Count > 0 && _actAs is null)
            errors.Add($"{ResourceType} grants permissions to itself, which only the caller type does");

        foreach (var relation in _relations)
        {
            if (relation.SubjectType is null)
            {
                errors.Add($"relation {ResourceType}#{relation.Name} has no subject type (Of)");
                continue;
            }

            if (relation.GrantedPermissions.Count == 0 && relation.PassedPermissions.Count == 0)
                errors.Add($"relation {ResourceType}#{relation.Name} gives no permission");

            foreach (var permission in relation.GrantedPermissions)
                Add(permission, PermissionTerm.Of(relation.Name));

            foreach (var (onSubject, onObject) in relation.PassedPermissions)
            {
                if (AccessCodes.ResourceTypeOf(onSubject) != relation.SubjectType)
                    errors.Add($"relation {ResourceType}#{relation.Name} passes {onSubject}, no permission of its subject type {relation.SubjectType}");

                foreach (var permission in onObject)
                    Add(permission, PermissionTerm.Arrow(relation.Name, onSubject));
            }
        }

        if (_actAs is not null && !terms.ContainsKey(_actAs))
            errors.Add($"{ResourceType} is the caller type with {_actAs}, which nothing grants");

        if (errors.Count > 0)
            throw new InvalidOperationException($"the policy of {ResourceType} is invalid: {string.Join("; ", errors)}");

        var resource = new ResourceSchema(ResourceType,
            _relations.Select(r => new RelationSchema(r.Name, r.SubjectType!, r.IsGrantable)).ToList(),
            terms.Select(t => new PermissionSchema(t.Key, t.Value)).ToList(),
            _actAs);

        var events = _relations.SelectMany(r => r.Markers(ResourceType)).ToList();
        foreach (var (eventType, ids) in _removedOn)
            events.Add(new RelationEventMarker(eventType, async (e, bus) =>
            {
                foreach (var id in ids(e))
                    await bus.PublishAsync(new EntityRemovedIntegrationEvent(Guid.NewGuid(), e.OccuredOn, ResourceType, EntityIds.Of(id)));
            }));

        return new ResourcePolicyParts(resource, events);
    }
}
