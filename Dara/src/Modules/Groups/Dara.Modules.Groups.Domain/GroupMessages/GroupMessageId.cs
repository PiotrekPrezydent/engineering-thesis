using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Groups.Domain.GroupMessages;

public record GroupMessageId(Guid Value) : BaseEntityId(Value);