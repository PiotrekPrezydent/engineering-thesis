using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Identity.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Application.Clients.Queries.GetRecentlyRevokedClients;

public class GetRecentlyRevokedClientsQueryHandler : IQueryHandler<GetRecentlyRevokedClientsQuery, List<(Guid ClientId, DateTime RevokedAt)>>
{
    private readonly IReadModel _readModel;

    public GetRecentlyRevokedClientsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<(Guid ClientId, DateTime RevokedAt)>> HandleAsync(GetRecentlyRevokedClientsQuery query)
    {
        var clients = await _readModel.Query<Client>()
            .Where(c => c.RevokedAt >= query.Since)
            .Select(c => new { c.Id, c.RevokedAt })
            .ToListAsync();

        return clients.Select(c => (c.Id.Value, c.RevokedAt!.Value)).ToList();
    }
}
