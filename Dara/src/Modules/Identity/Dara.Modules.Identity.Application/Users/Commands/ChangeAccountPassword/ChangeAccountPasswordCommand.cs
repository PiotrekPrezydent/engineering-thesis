using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.UserSessions.PanelSignIns;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Users.Commands.ChangeAccountPassword;

// the host takes both ids from the claims of the panel cookie ("sub" and "sid"); the other panel sign-ins of the
// account end in the same unit of work, the one of the cookie and the sessions of the other clients stay
public record ChangeAccountPasswordCommand(Guid UserId, Guid PanelSignInId, string CurrentPassword, string NewPassword) : ICommand;
