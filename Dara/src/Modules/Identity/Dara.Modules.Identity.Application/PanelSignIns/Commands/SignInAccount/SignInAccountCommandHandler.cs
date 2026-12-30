using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.PanelSignIns.Authentication;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.PanelSignIns;

namespace Dara.Modules.Identity.Application.PanelSignIns.Commands.SignInAccount;

// every sign-in is a new one (another browser) and acts as the main client of the account; it publishes nothing, the main
// client exists as long as the account does
internal class SignInAccountCommandHandler : ICommandHandler<SignInAccountCommand, AccountSignInResult>
{
    private readonly CredentialsVerifier _credentialsVerifier;
    private readonly IClientRepository _clients;
    private readonly IPanelSignInRepository _signIns;
    private readonly IdentityOptions _options;
    private readonly TimeProvider _timeProvider;

    public SignInAccountCommandHandler(CredentialsVerifier credentialsVerifier, IClientRepository clients, IPanelSignInRepository signIns, IdentityOptions options, TimeProvider timeProvider)
    {
        _credentialsVerifier = credentialsVerifier;
        _clients = clients;
        _signIns = signIns;
        _options = options;
        _timeProvider = timeProvider;
    }

    public async Task<AccountSignInResult> HandleAsync(SignInAccountCommand command)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var user = await _credentialsVerifier.VerifyAsync(command.Login, command.Password, now);
        if (user == null)
            return AccountSignInResult.Failed(AuthError.InvalidCredentials);

        // the rows of old browsers go here, no job cleans them
        foreach (var earlier in await _signIns.GetOfAccountAsync(user.Id))
        {
            if (earlier.IsOver(now, _options.PanelSignInIdleLifetime))
                _signIns.Remove(earlier);
        }

        var mainClient = await _clients.GetMainAsync(user.Id);
        var signIn = PanelSignIn.Start(user.Id, mainClient.Id, now);
        await _signIns.AddAsync(signIn);

        return AccountSignInResult.SignedIn(user.Id.Value, mainClient.Id.Value, signIn.Id.Value);
    }
}
