using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.Commands.ClearGroupAgent;

// internal, queued when the configuration was removed
internal record ClearGroupAgentCommand(Guid GroupId, Guid AgentConfigurationId) : ICommand;
