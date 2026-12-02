using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Orchestration.Application.Groups.EditChatClientProviderName;

public record EditChatClientProviderNameCommand(Guid GroupId, Guid RequesterId, string ChatClientProviderName) : ICommand;
