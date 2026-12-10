using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.UserSessions.Commands.SignOutClient;

// the host takes both ids from the claims of the client token
public record SignOutClientCommand(Guid UserId, Guid ClientId) : ICommand;
