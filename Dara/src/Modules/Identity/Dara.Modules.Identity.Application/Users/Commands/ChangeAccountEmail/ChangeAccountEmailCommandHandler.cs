using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;

namespace Dara.Modules.Identity.Application.Users.Commands.ChangeAccountEmail;

internal class ChangeAccountEmailCommandHandler : ICommandHandler<ChangeAccountEmailCommand>
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly IUserUniquenessChecker _uniquenessChecker;

    public ChangeAccountEmailCommandHandler(IUserRepository users, IPasswordHasher hasher, IUserUniquenessChecker uniquenessChecker)
    {
        _users = users;
        _hasher = hasher;
        _uniquenessChecker = uniquenessChecker;
    }

    public async Task HandleAsync(ChangeAccountEmailCommand command)
    {
        var user = await _users.GetByIdAsync(new UserId(command.UserId));
        user.ChangeEmail(command.NewEmail, command.CurrentPassword, _hasher, _uniquenessChecker);
    }
}
