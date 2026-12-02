using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Orchestration.Application.Groups.EditApiKey;

public record EditApiKeyCommand(Guid GroupId, Guid RequesterId, string ApiKey) : ICommand;
