using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Identity.Application.RevokeClient;

// final; the panel of the account
public record RevokeClientCommand(Guid UserId, Guid ClientId) : ICommand;
