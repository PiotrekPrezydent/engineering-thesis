using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Application.RoleAssignments.GetMyAssignments;

public class GetMyAssignmentsQueryHandler : IQueryHandler<GetMyAssignmentsQuery, List<RoleAssignmentDto>>
{
    private readonly IReadModel _readModel;
    private readonly IAuthorizationSchemaProvider _schema;

    public GetMyAssignmentsQueryHandler(IReadModel readModel, IAuthorizationSchemaProvider schema)
    {
        _readModel = readModel;
        _schema = schema;
    }

    public async Task<List<RoleAssignmentDto>> HandleAsync(GetMyAssignmentsQuery query)
    {
        var subjectId = query.SenderId.ToString("D");
        var assignments = await _readModel.Query<RoleAssignment>().Where(a => a.SubjectId == subjectId).ToListAsync();
        var schema = _schema.Current;

        return assignments
            .OrderBy(a => a.ObjectType, StringComparer.Ordinal)
            .ThenBy(a => a.RoleCode, StringComparer.Ordinal)
            .Select(a => new RoleAssignmentDto(query.SenderId, a.RoleCode, a.ObjectType, a.ObjectId,
                schema.FindRole(a.RoleCode) is null ? [] : schema.PermissionsOf(a.RoleCode).Order(StringComparer.Ordinal).ToList()))
            .ToList();
    }
}
