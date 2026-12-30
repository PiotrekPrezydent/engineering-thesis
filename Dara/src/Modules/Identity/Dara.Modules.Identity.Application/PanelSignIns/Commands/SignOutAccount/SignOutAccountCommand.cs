using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Identity.Application.PanelSignIns.Commands.SignOutAccount;

// the host takes both ids from the claims of the panel cookie ("sub" and "sid")
public record SignOutAccountCommand(Guid UserId, Guid PanelSignInId) : ICommand;
