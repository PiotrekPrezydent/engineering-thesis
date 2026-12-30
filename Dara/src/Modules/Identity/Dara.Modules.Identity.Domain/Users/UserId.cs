namespace Dara.Modules.Identity.Domain.Users;

public record UserId(Guid Value) : BaseEntityId(Value);
