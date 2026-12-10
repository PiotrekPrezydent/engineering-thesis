using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.RemoveAgentConfiguration;

public record RemoveAgentConfigurationCommand(Guid UserId, Guid AgentConfigurationId) : ICommand;
