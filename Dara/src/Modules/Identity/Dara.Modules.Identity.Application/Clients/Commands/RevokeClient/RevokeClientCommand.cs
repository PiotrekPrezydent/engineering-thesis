using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Clients.Commands.RevokeClient;

// final; the main client cannot be revoked
public record RevokeClientCommand(Guid UserId, Guid ClientId) : ICommand;
