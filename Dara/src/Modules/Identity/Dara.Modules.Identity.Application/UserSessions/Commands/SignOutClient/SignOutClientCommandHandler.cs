using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.UserSessions;

namespace Dara.Modules.Identity.Application.UserSessions.Commands.SignOutClient;

// a session of another account or an unknown one is left as it is; a repeated sign-out changes nothing
internal class SignOutClientCommandHandler : ICommandHandler<SignOutClientCommand>
{
    private readonly IUserSessionRepository _sessions;
    private readonly TimeProvider _timeProvider;

    public SignOutClientCommandHandler(IUserSessionRepository sessions, TimeProvider timeProvider)
    {
        _sessions = sessions;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(SignOutClientCommand command)
    {
        var session = await _sessions.FindByClientIdAsync(new ClientId(command.ClientId));
        if (session == null || session.UserId.Value != command.UserId)
            return;

        session.SignOut(_timeProvider.GetUtcNow().UtcDateTime);
    }
}
