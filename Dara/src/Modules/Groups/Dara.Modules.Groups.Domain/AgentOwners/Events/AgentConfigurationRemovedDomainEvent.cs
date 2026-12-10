using Dara.BuildingBlocks.Domain.Events;

namespace Dara.Modules.Groups.Domain.AgentOwners.Events;

// groups of the owner that use the configuration are cleared by their own commands
public record AgentConfigurationRemovedDomainEvent(UserId UserId, AgentConfigurationId AgentConfigurationId) : DomainEventBase;
