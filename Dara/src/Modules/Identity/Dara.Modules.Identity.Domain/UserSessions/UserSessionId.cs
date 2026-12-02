using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Identity.Domain.UserSessions;

public record UserSessionId(Guid Value) : BaseEntityId(Value);
