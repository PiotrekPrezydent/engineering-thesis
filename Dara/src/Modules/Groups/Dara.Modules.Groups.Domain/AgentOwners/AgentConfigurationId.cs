namespace Dara.Modules.Groups.Domain.AgentOwners;

// a group points at the configuration its agent uses
public record AgentConfigurationId(Guid Value) : BaseEntityId(Value);
