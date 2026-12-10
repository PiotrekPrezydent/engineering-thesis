using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.Ports;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Clients.Commands.RegisterClient;

// the code tells the account; the used code, the new client and its session with the first refresh token are saved
// together, so a code is used once
public class RegisterClientCommandHandler : ICommandHandler<RegisterClientCommand, ClientTokensResult>
{
    private readonly IUserRepository _users;
    private readonly IClientRepository _clients;
    private readonly IUserSessionRepository _sessions;
    private readonly IClientCodeFactory _codeFactory;
    private readonly IRefreshTokenFactory _tokenFactory;
    private readonly IdentityOptions _options;
    private readonly TimeProvider _timeProvider;

    public RegisterClientCommandHandler(IUserRepository users, IClientRepository clients, IUserSessionRepository sessions, IClientCodeFactory codeFactory, IRefreshTokenFactory tokenFactory, IdentityOptions options, TimeProvider timeProvider)
    {
        _users = users;
        _clients = clients;
        _sessions = sessions;
        _codeFactory = codeFactory;
        _tokenFactory = tokenFactory;
        _options = options;
        _timeProvider = timeProvider;
    }

    public async Task<ClientTokensResult> HandleAsync(RegisterClientCommand command)
    {
        // checked before the code is used up, so a wrong kind leaves the code open
        if (!TryParseKind(command.Kind, out var kind))
            return ClientTokensResult.Failed(AuthError.InvalidClientKind);

        if (string.IsNullOrWhiteSpace(command.Code))
            return ClientTokensResult.Failed(AuthError.InvalidRegistrationCode);

        var codeHash = _codeFactory.Hash(command.Code);
        var user = await _users.FindByClientRegistrationCodeHashAsync(codeHash);
        if (user == null)
            return ClientTokensResult.Failed(AuthError.InvalidRegistrationCode);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (!user.UseClientRegistrationCode(codeHash, now))
            return ClientTokensResult.Failed(AuthError.InvalidRegistrationCode);

        // a broken rule (a name too long) throws, so the unit of work saves nothing and the code stays open
        var deviceType = ClientDeviceTypeLabels.Parse(command.ClientDeviceType);
        var sameTypeCount = await _clients.CountClientsAsync(user.Id, deviceType);
        var client = Client.Register(user.Id, kind, deviceType, command.Name, sameTypeCount, now);
        await _clients.AddAsync(client);

        var lifetime = _options.RefreshTokenLifetime;
        var token = _tokenFactory.Create();
        await _sessions.AddAsync(UserSession.StartWithTokens(client.Id, user.Id, token.Hash, now, lifetime));

        return ClientTokensResult.Issued(user.Id.Value, client.Id.Value, token.Token, now + lifetime);
    }

    private static bool TryParseKind(string? value, out ClientKind kind)
    {
        switch (value)
        {
            case nameof(ClientKind.PluginHost):
                kind = ClientKind.PluginHost;
                return true;
            case nameof(ClientKind.Basic):
                kind = ClientKind.Basic;
                return true;
            default:
                kind = default;
                return false;
        }
    }
}
