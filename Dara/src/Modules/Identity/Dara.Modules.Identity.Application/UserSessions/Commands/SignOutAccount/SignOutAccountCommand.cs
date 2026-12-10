using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.UserSessions.PanelSignIns;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.UserSessions.Commands.SignOutAccount;

// the host takes both ids from the claims of the panel cookie ("sub" and "sid")
public record SignOutAccountCommand(Guid UserId, Guid PanelSignInId) : ICommand;
