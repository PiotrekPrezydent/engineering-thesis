using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Application.Clients.Queries.GetClient;

public class GetClientQueryHandler : IQueryHandler<GetClientQuery, ClientDto?>
{
    private readonly IReadModel _readModel;

    public GetClientQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<ClientDto?> HandleAsync(GetClientQuery query)
    {
        var clientId = new ClientId(query.ClientId);
        var client = await _readModel.Query<Client>().FirstOrDefaultAsync(c => c.Id == clientId);
        return client?.ToDto();
    }
}
