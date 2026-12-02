using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Identity.Application.Account;

// a wrong current password, a wrong format or a taken e-mail is a broken rule of the account
public record ChangeAccountEmailCommand(Guid UserId, string CurrentPassword, string NewEmail) : ICommand;
