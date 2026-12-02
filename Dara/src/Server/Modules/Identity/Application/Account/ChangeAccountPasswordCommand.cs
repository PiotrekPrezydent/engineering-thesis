using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Identity.Application.Account;

// the host takes both ids from the claims of the panel cookie ("sub" and "sid"); the other panel sign-ins of the
// account end in the same unit of work, the one of the cookie and the sessions of the clients of the hub stay
public record ChangeAccountPasswordCommand(Guid UserId, Guid PanelSignInId, string CurrentPassword, string NewPassword) : ICommand;
