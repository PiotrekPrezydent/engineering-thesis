using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Identity.Domain.UserSessions;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Application.UserSessions.Queries.GetRecentlyEndedSignIns;

internal class GetRecentlyEndedSignInsQueryHandler : IQueryHandler<GetRecentlyEndedSignInsQuery, List<(Guid ClientId, DateTime EndedAt)>>
{
    private readonly IReadModel _readModel;

    public GetRecentlyEndedSignInsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    // a new sign-in ended the one before it, and the end of a session ended the current one
    public async Task<List<(Guid ClientId, DateTime EndedAt)>> HandleAsync(GetRecentlyEndedSignInsQuery query)
    {
        var sessions = await _readModel.Query<UserSession>()
            .Where(s => s.SignedInAt >= query.Since || s.EndedAt >= query.Since)
            .Select(s => new { s.ClientId, s.SignedInAt, s.EndedAt })
            .ToListAsync();

        return sessions.Select(s => (s.ClientId.Value, s.EndedAt ?? s.SignedInAt)).ToList();
    }
}
