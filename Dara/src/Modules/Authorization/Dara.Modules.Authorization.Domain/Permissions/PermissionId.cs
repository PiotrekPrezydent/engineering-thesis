using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Permissions;

public record PermissionId(Guid Value) : BaseEntityId(Value);
