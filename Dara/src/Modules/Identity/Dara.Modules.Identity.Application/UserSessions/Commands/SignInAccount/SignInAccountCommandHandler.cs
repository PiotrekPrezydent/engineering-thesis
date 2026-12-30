using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Application.UserSessions.Authentication;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.UserSessions;

namespace Dara.Modules.Identity.Application.UserSessions.Commands.SignInAccount;

// every sign-in of the panel is a new sign-in of a browser in the session of the main client of the account; it
// publishes nothing, the main client exists as long as the account does
public class SignInAccountCommandHandler : ICommandHandler<SignInAccountCommand, AccountSignInResult>
{
    private readonly CredentialsVerifier _credentialsVerifier;
    private readonly IClientRepository _clients;
    private readonly IUserSessionRepository _sessions;
    private readonly IdentityOptions _options;
    private readonly TimeProvider _timeProvider;

    public SignInAccountCommandHandler(CredentialsVerifier credentialsVerifier, IClientRepository clients, IUserSessionRepository sessions, IdentityOptions options, TimeProvider timeProvider)
    {
        _credentialsVerifier = credentialsVerifier;
        _clients = clients;
        _sessions = sessions;
        _options = options;
        _timeProvider = timeProvider;
    }

    public async Task<AccountSignInResult> HandleAsync(SignInAccountCommand command)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var user = await _credentialsVerifier.VerifyAsync(command.Login, command.Password, now);
        if (user == null)
            return AccountSignInResult.Failed(AuthError.InvalidCredentials);

        var mainClient = await _clients.GetMainAsync(user.Id);
        var session = await _sessions.FindByClientIdAsync(mainClient.Id)
            ?? throw new InvalidOperationException($"the main client {mainClient.Id.Value} has no session");

        var signIn = session.StartPanelSignIn(now, _options.PanelSignInIdleLifetime);
        return AccountSignInResult.SignedIn(user.Id.Value, mainClient.Id.Value, signIn.Id.Value);
    }
}
