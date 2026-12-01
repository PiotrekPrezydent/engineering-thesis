using Dara.Server.Modules.Orchestration.Domain.Participants;

namespace Dara.Server.Modules.Orchestration.Domain.Groups;

// what an agent run takes of its group, without the api key: the key is read from the group when the model is called
public record GroupSnapshot(
    GroupId GroupId,
    string Name,
    ParticipantId OwnerId,
    IReadOnlyList<ParticipantId> ParticipantIds,
    string PromptMessagePrefix,
    string ChatClientProviderName,
    string ClientModelName,
    Uri? Endpoint);
