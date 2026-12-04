using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RoleAssignments.RevokeRole;

// the sender takes an additional role on one entity from a client, on the same terms as a grant
public record RevokeRoleCommand(Guid SenderId, Guid SubjectId, string RoleCode, string ObjectId) : ICommand;
