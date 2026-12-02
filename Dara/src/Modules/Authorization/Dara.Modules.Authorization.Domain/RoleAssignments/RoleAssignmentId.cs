using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RoleAssignments;

public record RoleAssignmentId(Guid Value) : BaseEntityId(Value);
