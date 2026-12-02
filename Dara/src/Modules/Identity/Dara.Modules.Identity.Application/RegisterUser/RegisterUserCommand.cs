using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Identity.Application.RegisterUser;

public record RegisterUserCommand(string Login, string Email, string Password) : ICommand<Guid>;
