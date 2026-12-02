using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Roles;

public record RoleId(Guid Value) : BaseEntityId(Value);
