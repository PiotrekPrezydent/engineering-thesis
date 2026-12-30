using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;

// a configuration of the owner of the group, null for a group without an agent
public record ChooseGroupAgentCommand(Guid GroupId, Guid EditorId, Guid? AgentConfigurationId) : ICommand;
