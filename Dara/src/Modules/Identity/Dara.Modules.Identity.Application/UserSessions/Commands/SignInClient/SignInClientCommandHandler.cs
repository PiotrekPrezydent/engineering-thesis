using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.Ports;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.UserSessions;

namespace Dara.Modules.Identity.Application.UserSessions.Commands.SignInClient;

// the code tells which client signs in; the code is used up in Client and the session of the client gets new tokens
// in the same unit of work; the tokens of the earlier copy of the app end
internal class SignInClientCommandHandler : ICommandHandler<SignInClientCommand, ClientTokensResult>
{
    private readonly IClientRepository _clients;
    private readonly IUserSessionRepository _sessions;
    private readonly IClientCodeFactory _codeFactory;
    private readonly IRefreshTokenFactory _tokenFactory;
    private readonly IdentityOptions _options;
    private readonly TimeProvider _timeProvider;

    public SignInClientCommandHandler(IClientRepository clients, IUserSessionRepository sessions, IClientCodeFactory codeFactory, IRefreshTokenFactory tokenFactory, IdentityOptions options, TimeProvider timeProvider)
    {
        _clients = clients;
        _sessions = sessions;
        _codeFactory = codeFactory;
        _tokenFactory = tokenFactory;
        _options = options;
        _timeProvider = timeProvider;
    }

    public async Task<ClientTokensResult> HandleAsync(SignInClientCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Code))
            return ClientTokensResult.Failed(AuthError.InvalidLoginCode);

        var codeHash = _codeFactory.Hash(command.Code);
        var client = await _clients.FindByLoginCodeHashAsync(codeHash);
        if (client == null)
            return ClientTokensResult.Failed(AuthError.InvalidLoginCode);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (!client.ConsumeLoginCode(codeHash, now))
            return ClientTokensResult.Failed(AuthError.InvalidLoginCode);

        // registered together with the client, and only a client with a session gets a code
        var session = await _sessions.FindByClientIdAsync(client.Id)
            ?? throw new InvalidOperationException($"client {client.Id.Value} has no session");

        var lifetime = _options.RefreshTokenLifetime;
        var token = _tokenFactory.Create();
        session.SignIn(token.Hash, now, lifetime);

        return ClientTokensResult.Issued(client.UserId.Value, client.Id.Value, token.Token, now + lifetime);
    }
}
