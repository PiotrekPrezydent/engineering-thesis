namespace Dara.Server.Modules.Plugins.Application.Collections.GetCollections;

public record CollectionDto(Guid Id, string Name, string? Description, bool IsDefault, Guid CreatorId, bool IsSubscribed);
