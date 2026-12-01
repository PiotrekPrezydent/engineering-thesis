using Dara.Server.Apps.API.Common.Hosting;
using Dara.Server.Apps.API.Common.Presence;
using Dara.Server.Modules.Orchestration.Application.Presence;

namespace Dara.Server.Apps.API.Modules.Orchestration;

// the presence of the hub for orchestration (TASK-ENG-046-D02): a participant is online while its client has a hub
// connection
public sealed class HubParticipantPresence : IParticipantPresence, IHostBound
{
    private ClientPresenceTracker? _presence;

    public void Bind(IServiceProvider services)
    {
        _presence = services.GetRequiredService<ClientPresenceTracker>();
    }

    public bool IsOnline(Guid participantId)
    {
        var presence = _presence ?? throw new InvalidOperationException($"{nameof(HubParticipantPresence)} is used before the host is built");
        return presence.IsOnline(participantId);
    }
}
