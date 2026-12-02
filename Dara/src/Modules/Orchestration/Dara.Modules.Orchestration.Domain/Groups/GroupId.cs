using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Orchestration.Domain.Groups;

public record GroupId(Guid Value) : BaseEntityId(Value);