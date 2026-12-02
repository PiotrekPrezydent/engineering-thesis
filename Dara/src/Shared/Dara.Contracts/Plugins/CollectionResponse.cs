namespace Dara.Contracts.Plugins;

public record CollectionResponse(Guid Id, string Name, string? Description, bool IsDefault, Guid CreatorId, bool IsSubscribed);
