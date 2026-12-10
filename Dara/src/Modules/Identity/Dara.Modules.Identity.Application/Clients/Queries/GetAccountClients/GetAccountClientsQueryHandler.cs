using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Application.Clients.Queries.GetAccountClients;

public class GetAccountClientsQueryHandler : IQueryHandler<GetAccountClientsQuery, List<ClientDto>>
{
    private readonly IReadModel _readModel;

    public GetAccountClientsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<ClientDto>> HandleAsync(GetAccountClientsQuery query)
    {
        var userId = new UserId(query.UserId);
        var clients = await _readModel.Query<Client>()
            .Where(c => c.UserId == userId && (query.IncludeRevoked || c.RevokedAt == null))
            .OrderBy(c => c.RegisteredAt)
            .ThenBy(c => c.Name)
            .ToListAsync();

        return clients.Select(c => c.ToDto()).ToList();
    }
}
