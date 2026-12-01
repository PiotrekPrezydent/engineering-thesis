using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Orchestration.Application.Participants.GetParticipantTools;

public class GetParticipantToolsQueryHandler : IQueryHandler<GetParticipantToolsQuery, List<ParticipantToolDto>>
{
    private readonly IReadModel _readModel;

    public GetParticipantToolsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<ParticipantToolDto>> HandleAsync(GetParticipantToolsQuery query)
    {
        var participant = await _readModel.Query<Participant>()
            .Include(p => p.Tools)
            .FirstOrDefaultAsync(p => p.Id.Match(query.ParticipantId));

        return participant?.Tools
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .Select(t => new ParticipantToolDto(t.Id.Value, t.InstallationId.Value, t.Name, t.Description))
            .ToList() ?? [];
    }
}
