using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Identity.Domain.UserSessions;

public record RefreshTokenId(Guid Value) : BaseEntityId(Value);