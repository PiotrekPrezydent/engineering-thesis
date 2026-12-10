using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Clients.Commands.RenameClient;

// the name of the main client never changes
public record RenameClientCommand(Guid UserId, Guid ClientId, string Name) : ICommand;
