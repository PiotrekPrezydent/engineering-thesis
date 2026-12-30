using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.Groups.Commands.RegenerateJoinCode;

// without a date the new code does not expire
public record RegenerateJoinCodeCommand(Guid GroupId, Guid EditorId, DateTime? ExpiresAt) : ICommand<RegenerateJoinCodeResult>;
