using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Identity.Domain.Clients;

public record ClientLoginCodeId(Guid Value) : BaseEntityId(Value);