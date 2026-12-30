using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Identity.Application.Users.Commands.ChangeAccountEmail;

// a wrong current password, a wrong format or a taken e-mail is a broken rule of the account
public record ChangeAccountEmailCommand(Guid UserId, string CurrentPassword, string NewEmail) : ICommand;
