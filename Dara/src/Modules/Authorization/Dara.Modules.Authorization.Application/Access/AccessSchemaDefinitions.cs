using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Authorization.Domain.Access;

namespace Dara.Modules.Authorization.Application.Access;

// the access schemas of all modules (each checked alone by its policy builder) as the one schema of the domain
public static class AccessSchemaDefinitions
{
    public static AccessSchema ToSchema(IEnumerable<ModuleAccessSchema> modules)
    {
        return AccessSchema.Create(modules.SelectMany(m => m.Resources.Select(r => new SchemaResource(r.Type, m.Module,
            r.Relations.Select(x => new SchemaRelation(r.Type, x.Name, x.SubjectType, x.Grantable)).ToList(),
            r.Permissions.Select(p => new SchemaPermission(p.Code, p.Terms.Select(t => new SchemaTerm(t.Relation, t.SubjectPermission)).ToList())).ToList(),
            r.ActAsPermission))));
    }
}