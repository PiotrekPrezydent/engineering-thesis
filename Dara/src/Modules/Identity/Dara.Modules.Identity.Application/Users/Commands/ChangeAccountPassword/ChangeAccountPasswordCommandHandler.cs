using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Domain.UserSessions.PanelSignIns;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;

namespace Dara.Modules.Identity.Application.Users.Commands.ChangeAccountPassword;

public class ChangeAccountPasswordCommandHandler : ICommandHandler<ChangeAccountPasswordCommand>
{
    private readonly IUserRepository _users;
    private readonly IUserSessionRepository _sessions;
    private readonly IPasswordHasher _hasher;
    private readonly TimeProvider _timeProvider;

    public ChangeAccountPasswordCommandHandler(IUserRepository users, IUserSessionRepository sessions, IPasswordHasher hasher, TimeProvider timeProvider)
    {
        _users = users;
        _sessions = sessions;
        _hasher = hasher;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(ChangeAccountPasswordCommand command)
    {
        var user = await _users.GetByIdAsync(new UserId(command.UserId));
        user.ChangePassword(command.CurrentPassword, command.NewPassword, _hasher);

        // a sign-in of another account or an unknown one is left as it is, like in the sign-out
        var signInId = new PanelSignInId(command.PanelSignInId);
        var session = await _sessions.FindByPanelSignInIdAsync(signInId);
        if (session == null || session.UserId.Value != command.UserId)
            return;

        session.SignOutOtherPanelSignIns(signInId, _timeProvider.GetUtcNow().UtcDateTime);
    }
}
