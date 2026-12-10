using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Clients.Commands;

// a client of the account of the command: a missing client and a client of another account both break
// ClientMustBelongToUserRule, so the caller cannot tell them apart
internal static class OwnedClient
{
    public static async Task<Client> GetAsync(this IClientRepository clients, Guid userId, Guid clientId)
    {
        var client = await clients.FindByIdAsync(new ClientId(clientId));
        if (client == null)
            throw new BusinessRuleValidationException(new ClientMustBelongToUserRule(false));

        client.EnsureOwnedBy(new UserId(userId));
        return client;
    }
}
