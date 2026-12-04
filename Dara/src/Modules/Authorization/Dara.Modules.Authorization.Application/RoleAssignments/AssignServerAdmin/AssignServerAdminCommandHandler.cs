using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.RoleAssignments;

namespace Dara.Modules.Authorization.Application.RoleAssignments.AssignServerAdmin;

// a second seed of the same client changes nothing
public class AssignServerAdminCommandHandler : ICommandHandler<AssignServerAdminCommand>
{
    private readonly IRoleAssignmentRepository _assignments;
    private readonly IAuthorizationSchemaProvider _schema;

    public AssignServerAdminCommandHandler(IRoleAssignmentRepository assignments, IAuthorizationSchemaProvider schema)
    {
        _assignments = assignments;
        _schema = schema;
    }

    public async Task HandleAsync(AssignServerAdminCommand command)
    {
        var role = _schema.Current.FindRole(AuthorizationAccessControl.ServerAdminRole)
            ?? throw new InvalidOperationException($"role {AuthorizationAccessControl.ServerAdminRole} is not in the stored schema");
        var subjectId = EntityIds.Of(command.SubjectId);

        if (await _assignments.FindAsync(subjectId, role.Code, RoleAssignment.AllEntities) is not null)
            return;

        await _assignments.AddAsync(RoleAssignment.Assign(subjectId, role, RoleAssignment.AllEntities));
    }
}
