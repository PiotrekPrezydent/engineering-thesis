using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.Application.Schema;

// the declarations of all modules (each checked alone by ModuleCompositionRootBase) as one schema of the domain
public static class AuthorizationSchemaDefinitions
{
    public static SchemaModel ToModel(IEnumerable<IModuleAuthorizationDefinition> definitions)
    {
        var all = definitions.ToList();
        return SchemaModel.Create(
            all.SelectMany(d => d.GetEntityTypes().Select(t => new SchemaEntityType(t.Code, d.ModuleName, t.IsCaller))),
            all.SelectMany(d => d.GetPermissions().Select(p => new SchemaPermission(p.Code, p.EntityType.Code))),
            all.SelectMany(d => d.GetRoles().Select(r => new SchemaRole(r.Code, r.EntityType.Code, d.ModuleName,
                r.Permissions.Select(p => p.Code).ToList(), r.Subordinates.Select(s => s.Code).ToList(), r.ManageableRoleCodes.ToList(), r.HeldBySelf))),
            all.SelectMany(d => d.GetRelations().Select(r => new SchemaRelation(r.Name, r.ObjectType.Code, r.SubjectTypeCode,
                r.Grants.Select(g => g.Code).ToList(), r.Passes.Select(p => new SchemaRolePass(p.OnSubjectCode, p.OnObject.Code)).ToList(),
                r.IsManageable))));
    }
}
