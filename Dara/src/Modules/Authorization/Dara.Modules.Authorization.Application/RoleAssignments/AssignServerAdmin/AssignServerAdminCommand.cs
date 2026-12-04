using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RoleAssignments.AssignServerAdmin;

// a seed makes a client the administrator of the server (authorization.server#admin on every entity of
// authorization.server); no endpoint sends it
public record AssignServerAdminCommand(Guid SubjectId) : ICommand;
