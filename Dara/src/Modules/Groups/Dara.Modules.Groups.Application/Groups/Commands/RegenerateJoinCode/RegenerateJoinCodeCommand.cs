using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.Groups;

namespace Dara.Modules.Groups.Application.Groups.Commands.RegenerateJoinCode;

// without a date the new code does not expire; returns the new code
public record RegenerateJoinCodeCommand(Guid GroupId, Guid OwnerId, DateTime? ExpiresAt) : ICommand<JoinCode>;
