namespace Dara.Modules.Groups.Domain.AgentOwners;

// an account of identity, kept as the module's own id
public record UserId(Guid Value) : BaseEntityId(Value);
