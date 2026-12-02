using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Identity.Domain.Users.ClientRegistrationCodes;

public record ClientRegistrationCodeId(Guid Value) : BaseEntityId(Value);