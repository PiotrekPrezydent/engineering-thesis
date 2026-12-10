using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.Members.Tools;

// what a run freezes at its start: members connected now that may run tools and have some, without loading aggregates
public class MemberToolsReader
{
    private readonly IReadModel _readModel;
    private readonly IClientConnections _connections;

    public MemberToolsReader(IReadModel readModel, IClientConnections connections)
    {
        _readModel = readModel;
        _connections = connections;
    }

    public async Task<IReadOnlyList<MemberSnapshot>> ForRunAsync(IReadOnlyList<MemberId> memberIds)
    {
        var connected = memberIds.Where(id => _connections.IsConnected(id.Value)).Distinct().ToList();
        if (connected.Count == 0)
            return [];

        // a pending member has an empty user id
        var pending = new UserId(Guid.Empty);
        var members = await _readModel.Query<Member>()
            .Include(m => m.Installations)
            .Where(m => connected.Contains(m.Id) && !m.IsRevoked && m.Kind == ClientKind.PluginHost && m.UserId != pending)
            .ToListAsync();

        return members
            .Select(m => new MemberSnapshot(
                m.Id,
                m.UserId,
                m.Name,
                m.Installations.SelectMany(i => i.Tools.Select(t => RunTool.From(i.Id, t))).ToList()))
            .Where(m => m.Tools.Count > 0)
            .ToList();
    }
}
