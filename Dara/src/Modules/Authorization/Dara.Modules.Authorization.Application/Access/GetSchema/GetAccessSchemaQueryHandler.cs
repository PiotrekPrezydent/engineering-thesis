using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Authorization.Application.Access.GetSchema;

public class GetAccessSchemaQueryHandler : IQueryHandler<GetAccessSchemaQuery, List<AccessResourceDto>>
{
    private readonly IAccessSchemaProvider _schema;

    public GetAccessSchemaQueryHandler(IAccessSchemaProvider schema)
    {
        _schema = schema;
    }

    public Task<List<AccessResourceDto>> HandleAsync(GetAccessSchemaQuery query)
    {
        return Task.FromResult(_schema.Current.Resources
            .Select(r => new AccessResourceDto(r.Type, r.Module,
                r.Relations.Select(x => new AccessRelationDto(x.Name, x.SubjectType, x.Grantable)).ToList(),
                r.Permissions.Select(p => new AccessPermissionDto(p.Code, p.Expression)).ToList()))
            .ToList());
    }
}