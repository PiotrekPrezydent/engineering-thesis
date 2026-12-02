using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Groups.Domain.Groups;

public record GroupId(Guid Value) : BaseEntityId(Value);