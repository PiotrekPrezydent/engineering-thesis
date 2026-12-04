using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Domain.Events;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// the policy of one resource type: its relations and what each gives; a relation that gives permissions, includes or
// manages other relations, is held by itself, has no subject (a role only, e.g. the reader of a group) or is the
// target of a pass is a role "{resourceType}#{relation}" for the engine; a relation with a subject that only passes
// roles of its subject to other relations (parent, creator) is a link, not a role (ADR-0035, point 17)
public sealed class ResourcePolicyBuilder<TResource, TRelation, TPermission> : IResourcePolicy
    where TResource : IAccessResource
    where TRelation : class, IResourceRelation<TResource>
    where TPermission : class, IResourcePermission<TResource>
{
    private readonly List<RelationPolicyBuilder<TResource, TRelation, TPermission>> _relations = [];
    private readonly List<(Type EventType, Func<IDomainEvent, IEnumerable<Guid>> Ids)> _removedOn = [];
    private bool _isCaller;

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

    // the one resource whose entities call the server (identity.client)
    public ResourcePolicyBuilder<TResource, TRelation, TPermission> IsCaller()
    {
        _isCaller = true;
        return this;
    }

    // the entity is gone for good after this domain event: its tuples and additional roles disappear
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
        var type = new EntityTypeDefinition(ResourceType) { IsCaller = _isCaller };
        var byName = _relations.ToDictionary(r => r.Name, StringComparer.Ordinal);
        foreach (var name in _relations.SelectMany(r => r.ReferencedRelations()).Where(n => !byName.ContainsKey(n)))
            throw new InvalidOperationException($"the policy of {ResourceType} refers to relation {name} it does not declare");

        var referenced = _relations.SelectMany(r => r.ReferencedRelations()).ToHashSet(StringComparer.Ordinal);
        var roleNames = _relations.Where(r => r.IsRole || referenced.Contains(r.Name)).Select(r => r.Name).ToHashSet(StringComparer.Ordinal);

        var permissions = _relations.SelectMany(r => r.PermissionCodes).Distinct(StringComparer.Ordinal)
            .Select(code => new PermissionDefinition(code, type)).ToList();
        var permissionsByCode = permissions.ToDictionary(p => p.Code, StringComparer.Ordinal);

        var roles = new Dictionary<string, RoleDefinition>(StringComparer.Ordinal);
        var building = new HashSet<string>(StringComparer.Ordinal);

        RoleDefinition RoleOf(string name)
        {
            if (roles.TryGetValue(name, out var built))
                return built;

            if (!roleNames.Contains(name))
                throw new InvalidOperationException($"relation {ResourceType}#{name} is a link, not a role");

            if (!building.Add(name))
                throw new InvalidOperationException($"relation {ResourceType}#{name} includes itself");

            var relation = byName[name];
            var role = new RoleDefinition(AccessCodes.Role(ResourceType, name), type, relation.PermissionCodes.Select(c => permissionsByCode[c]).ToList())
            {
                Subordinates = relation.IncludedRelations.Select(RoleOf).ToList(),
                ManageableRoleCodes = relation.ManagedRelations.Select(n => AccessCodes.Role(ResourceType, n)).ToList(),
                HeldBySelf = relation.IsHeldBySelf
            };

            building.Remove(name);
            roles[name] = role;
            return role;
        }

        foreach (var name in _relations.Select(r => r.Name).Where(roleNames.Contains))
            RoleOf(name);

        var relations = new List<RelationDefinition>();
        var events = new List<RelationEventMarker>();
        foreach (var relation in _relations.Where(r => r.SubjectType is not null))
        {
            var definition = new RelationDefinition(relation.Name, type, relation.SubjectType!)
            {
                Grants = relation.IsDirect ? [RoleOf(relation.Name)] : [],
                Passes = relation.Passes.Select(p => new RolePass(AccessCodes.Role(relation.SubjectType!, p.SubjectRelation), RoleOf(p.ObjectRelation ?? relation.Name))).ToList(),
                IsManageable = relation.IsManageable
            };

            relations.Add(definition);
            events.AddRange(relation.Markers(definition));
        }

        foreach (var relation in _relations.Where(r => r.SubjectType is null && r.HasSubjectOnlySettings))
            throw new InvalidOperationException($"relation {ResourceType}#{relation.Name} has no subject (From), so it has no tuples to establish, pass or mark");

        foreach (var (eventType, ids) in _removedOn)
            events.Add(new RelationEventMarker(eventType, async (e, bus) =>
            {
                foreach (var id in ids(e))
                    await bus.PublishAsync(type.Removed(id, e.OccuredOn));
            }));

        return new ResourcePolicyParts(type, permissions, _relations.Where(r => roles.ContainsKey(r.Name)).Select(r => roles[r.Name]).ToList(), relations, events);
    }
}
