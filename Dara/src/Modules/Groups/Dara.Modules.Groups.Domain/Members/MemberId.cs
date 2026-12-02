using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Groups.Domain.Members;

public record MemberId(Guid Value) : BaseEntityId(Value);