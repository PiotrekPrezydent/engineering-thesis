using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Orchestration.Application.Groups.EditPromptMessagePrefix;

public record EditPromptMessagePrefixCommand(Guid GroupId, Guid RequesterId, string PromptMessagePrefix) : ICommand;
