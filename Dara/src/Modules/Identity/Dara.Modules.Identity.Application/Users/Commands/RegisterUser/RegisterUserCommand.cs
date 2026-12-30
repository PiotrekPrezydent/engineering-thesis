using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Identity.Application.Users.Commands.RegisterUser;

// the result is the id of the account
public record RegisterUserCommand(string Login, string Email, string Password) : ICommand<Guid>;
