using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.PanelSignIns;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;

namespace Dara.Modules.Identity.Application.Users.Commands.ChangeAccountPassword;

internal class ChangeAccountPasswordCommandHandler : ICommandHandler<ChangeAccountPasswordCommand>
{
    private readonly IUserRepository _users;
    private readonly IPanelSignInRepository _signIns;
    private readonly IClientRepository _clients;
    private readonly IPasswordHasher _hasher;
    private readonly TimeProvider _timeProvider;

    public ChangeAccountPasswordCommandHandler(IUserRepository users, IPanelSignInRepository signIns, IClientRepository clients, IPasswordHasher hasher, TimeProvider timeProvider)
    {
        _users = users;
        _signIns = signIns;
        _clients = clients;
        _hasher = hasher;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(ChangeAccountPasswordCommand command)
    {
        var user = await _users.GetByIdAsync(new UserId(command.UserId));
        user.ChangePassword(command.CurrentPassword, command.NewPassword, _hasher);

        // every other browser must sign in again
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        foreach (var signIn in await _signIns.GetOfAccountAsync(user.Id))
        {
            if (signIn.Id.Value != command.PanelSignInId)
                signIn.SignOut(now);
        }

        foreach (var client in await _clients.GetWithLoginCodeAsync(user.Id))
            client.CancelLoginCode();
    }
}
