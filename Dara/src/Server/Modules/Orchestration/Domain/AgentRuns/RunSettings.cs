using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns;

// what a run keeps of its group, without the api key
public record RunSettings(string GroupName, string ProviderName, string ModelName, Uri? Endpoint) : IValueObject;
