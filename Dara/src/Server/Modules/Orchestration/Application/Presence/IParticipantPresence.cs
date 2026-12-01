namespace Dara.Server.Modules.Orchestration.Application.Presence;

// which clients are connected now; the host knows it from the hub, the module asks only when a run starts, so the
// model never plans with a device that cannot take a step (TASK-ENG-046-D02)
public interface IParticipantPresence
{
    bool IsOnline(Guid participantId);
}
