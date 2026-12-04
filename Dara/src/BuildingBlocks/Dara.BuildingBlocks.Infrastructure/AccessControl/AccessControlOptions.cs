using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// the resource policies of one module, declared in ConfigureAccessControl of its composition root (ADR-0035, points
// 17-20):
// options.AddResourcePolicy<GroupResource, GroupRelation, GroupPermission>(group =>
// {
//     group.Relation(GroupRelation.Owner).From(GroupsAccessControl.IdentityClient).Through(GroupsAccessControl.ClientActor)
//         .Grants(GroupPermission.Configure, GroupPermission.ManageAccess).Includes(GroupRelation.Member)
//         .EstablishedOn<NewGroupCreatedDomainEvent>(e => (e.GroupId.Value, e.CreatorId.Value));
//     group.Relation(GroupRelation.Member).Grants(GroupPermission.Read);
// });
// they build the authorization definition of the module (types, permissions, roles, relations) and the map of the
// domain events after which the module publishes its relations
public sealed class AccessControlOptions
{
    private readonly List<IResourcePolicy> _policies = [];

    public AccessControlOptions AddResourcePolicy<TResource, TRelation, TPermission>(Action<ResourcePolicyBuilder<TResource, TRelation, TPermission>> configure)
        where TResource : IAccessResource
        where TRelation : class, IResourceRelation<TResource>
        where TPermission : class, IResourcePermission<TResource>
    {
        if (_policies.Any(p => p.ResourceType == TResource.ResourceType))
            throw new InvalidOperationException($"the policy of {TResource.ResourceType} is declared more than once");

        var builder = new ResourcePolicyBuilder<TResource, TRelation, TPermission>();
        configure(builder);
        _policies.Add(builder);
        return this;
    }

    // the definition of the module and its relation events; the definition is checked by ModuleCompositionRootBase
    public ModuleAccessPolicy Build(string moduleName)
    {
        var parts = _policies.Select(p => p.Build()).ToList();
        var definition = new ModuleAuthorizationDefinition(moduleName,
            parts.Select(p => p.EntityType).ToList(),
            parts.SelectMany(p => p.Permissions).ToList(),
            parts.SelectMany(p => p.Roles).ToList(),
            parts.SelectMany(p => p.Relations).ToList());

        return new ModuleAccessPolicy(definition, new RelationEventMap(parts.SelectMany(p => p.Events)));
    }
}

public sealed record ModuleAccessPolicy(ModuleAuthorizationDefinition Definition, RelationEventMap Events);

internal interface IResourcePolicy
{
    string ResourceType { get; }

    ResourcePolicyParts Build();
}

internal sealed record ResourcePolicyParts(
    EntityTypeDefinition EntityType,
    IReadOnlyList<PermissionDefinition> Permissions,
    IReadOnlyList<RoleDefinition> Roles,
    IReadOnlyList<RelationDefinition> Relations,
    IReadOnlyList<RelationEventMarker> Events);
