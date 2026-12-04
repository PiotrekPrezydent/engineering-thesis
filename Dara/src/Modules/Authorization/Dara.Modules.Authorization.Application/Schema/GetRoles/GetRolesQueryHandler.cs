using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.Schema.GetRoles;

public class GetRolesQueryHandler : IQueryHandler<GetRolesQuery, List<RoleDto>>
{
    private readonly IAuthorizationSchemaProvider _schema;

    public GetRolesQueryHandler(IAuthorizationSchemaProvider schema)
    {
        _schema = schema;
    }

    public Task<List<RoleDto>> HandleAsync(GetRolesQuery query)
    {
        var schema = _schema.Current;
        return Task.FromResult(schema.Model.Roles
            .OrderBy(r => r.Module, StringComparer.Ordinal)
            .ThenBy(r => r.Code, StringComparer.Ordinal)
            .Select(r => new RoleDto(r.Code, r.EntityType, r.Module, schema.PermissionsOf(r.Code).Order(StringComparer.Ordinal).ToList(),
                r.ManageableRoleCodes.ToList()))
            .ToList());
    }
}
