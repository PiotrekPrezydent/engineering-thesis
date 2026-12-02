using Dara.Modules.Orchestration.Application.Presence;

namespace Dara.Modules.Orchestration.Infrastructure.Presence;

// a host without a hub (module tests) treats every participant as connected
public sealed class EveryParticipantOnline : IParticipantPresence
{
    public bool IsOnline(Guid participantId) => true;
}
