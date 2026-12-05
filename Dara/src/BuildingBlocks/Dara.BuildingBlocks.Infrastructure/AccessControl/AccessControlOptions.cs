using System.Text.RegularExpressions;
using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// the resource policies of one module, declared in ConfigureAccessControl of its composition root:
// options.AddResourcePolicy<GroupResource, GroupRelation, GroupPermission>(group =>
// {
//     group.Relation(GroupRelation.Owner).Of(IdentityAccess.Client)
//         .Grants(GroupPermission.Read, GroupPermission.Configure)
//         .EstablishedOn<NewGroupCreatedDomainEvent>(e => (e.GroupId.Value, e.CreatorId.Value));
//     group.Relation(GroupRelation.Member).Of(IdentityAccess.Client).Grants(GroupPermission.Read);
// });
// they build the access schema of the module (resources, relations, permissions as sums of relations and arrows) and
// the map of the domain events after which the module publishes its relations
public sealed partial class AccessControlOptions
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

    // the schema of the module and its relation events; what one module can be checked for alone is checked here (the
    // formats of AccessCodes), the rest when Authorization joins the schemas of all modules
    public ModuleAccessPolicy Build(string moduleName)
    {
        var parts = _policies.Select(p => p.Build()).ToList();
        var schema = new ModuleAccessSchema(moduleName, parts.Select(p => p.Resource).ToList());

        var errors = Validate(schema).ToList();
        if (errors.Count > 0)
            throw new InvalidOperationException($"module {moduleName} has an invalid access policy: {string.Join("; ", errors)}");

        return new ModuleAccessPolicy(schema, new RelationEventMap(parts.SelectMany(p => p.Events)));
    }

    private static IEnumerable<string> Validate(ModuleAccessSchema schema)
    {
        if (!Name().IsMatch(schema.Module))
            yield return $"module name {schema.Module} is not in lower case snake case";

        foreach (var resource in schema.Resources)
        {
            if (!resource.Type.StartsWith(schema.Module + ".", StringComparison.Ordinal) || !TypeCode().IsMatch(resource.Type))
                yield return $"type {resource.Type} is not {schema.Module}.<resource>";

            foreach (var relation in resource.Relations.Where(r => !Name().IsMatch(r.Name)))
                yield return $"relation {resource.Type}#{relation.Name} is not named in snake case";

            foreach (var relation in resource.Relations.Where(r => !TypeCode().IsMatch(r.SubjectType)))
                yield return $"relation {resource.Type}#{relation.Name} has subject type {relation.SubjectType}, which is no <module>.<resource>";

            foreach (var permission in resource.Permissions)
            {
                var prefix = resource.Type + ":";
                if (!permission.Code.StartsWith(prefix, StringComparison.Ordinal) || !Name().IsMatch(permission.Code[prefix.Length..]))
                    yield return $"permission {permission.Code} is not {resource.Type}:<action>";
            }
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex Name();

    [GeneratedRegex("^[a-z][a-z0-9_]*\\.[a-z][a-z0-9_]*$")]
    private static partial Regex TypeCode();
}

public sealed record ModuleAccessPolicy(ModuleAccessSchema Schema, RelationEventMap Events);

internal interface IResourcePolicy
{
    string ResourceType { get; }

    ResourcePolicyParts Build();
}

internal sealed record ResourcePolicyParts(ResourceSchema Resource, IReadOnlyList<RelationEventMarker> Events);
