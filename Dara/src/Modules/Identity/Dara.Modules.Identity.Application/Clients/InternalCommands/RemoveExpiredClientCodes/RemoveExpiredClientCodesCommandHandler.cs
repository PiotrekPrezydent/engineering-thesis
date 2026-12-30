using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Clients.InternalCommands.RemoveExpiredClientCodes;

// a limited number at once; what is left goes in the next round
internal class RemoveExpiredClientCodesCommandHandler : ICommandHandler<RemoveExpiredClientCodesCommand>
{
    private const int MaxOwners = 200;

    private readonly IUserRepository _users;
    private readonly IClientRepository _clients;
    private readonly TimeProvider _timeProvider;

    public RemoveExpiredClientCodesCommandHandler(IUserRepository users, IClientRepository clients, TimeProvider timeProvider)
    {
        _users = users;
        _clients = clients;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(RemoveExpiredClientCodesCommand command)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        foreach (var user in await _users.GetWithExpiredClientRegistrationCodesAsync(now, MaxOwners))
            user.RemoveExpiredClientRegistrationCodes(now);

        foreach (var client in await _clients.GetWithExpiredLoginCodeAsync(now, MaxOwners))
            client.RemoveExpiredLoginCode(now);
    }
}
