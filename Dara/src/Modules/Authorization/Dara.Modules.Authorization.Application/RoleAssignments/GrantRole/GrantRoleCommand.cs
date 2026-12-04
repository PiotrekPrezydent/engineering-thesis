using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RoleAssignments.GrantRole;

// the sender (the calling client) gives a client an additional role on one entity of the type of the role
// (ObjectId: its id in text form)
public record GrantRoleCommand(Guid SenderId, Guid SubjectId, string RoleCode, string ObjectId) : ICommand;
