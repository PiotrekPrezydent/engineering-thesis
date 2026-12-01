using Dara.Server.Modules.Orchestration.Application.Presence;

namespace Dara.Server.Modules.Orchestration.IntegrationTests.Fakes;

// every participant is online until a test takes it offline
public class TestPresence : IParticipantPresence
{
    private readonly HashSet<Guid> _offline = new();
    private readonly Lock _lock = new();

    public bool IsOnline(Guid participantId)
    {
        lock (_lock)
            return !_offline.Contains(participantId);
    }

    public void SetOffline(Guid participantId)
    {
        lock (_lock)
            _offline.Add(participantId);
    }
}