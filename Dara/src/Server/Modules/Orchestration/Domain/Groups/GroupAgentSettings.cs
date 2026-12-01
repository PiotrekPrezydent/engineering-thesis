using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.Groups;

// how the group talks to the model, without the api key kept by the group itself;
// the endpoint is the address of a local model server, cloud providers do not need it
public record GroupAgentSettings(
    string PromptMessagePrefix,
    string ChatClientProviderName,
    string ClientModelName,
    Uri? Endpoint) : IValueObject;
